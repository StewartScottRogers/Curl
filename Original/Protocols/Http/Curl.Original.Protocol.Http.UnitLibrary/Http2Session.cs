using System.Runtime.ExceptionServices;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// One connection speaking HTTP/2 for the HTTP handler: the frame layer over the
/// <see cref="IConnection" /> and the two HPACK contexts every stream on it shares. The client
/// preface goes out with the first request, as curl 8.21.0 sends it before the first HEADERS
/// without waiting for the server's SETTINGS (measured, BL-658 Notes).
/// </summary>
/// <remarks>
/// <para>
/// The session outlives its transfer when the connection is pooled (BL-817, ADR-0159 point 5):
/// the handler hands it to the connection (<see cref="IConnection.TryHoldSession" />) and the
/// next transfer to the origin continues it - the next odd stream, the same HPACK tables, no
/// second preface. It keeps reading and writing through the connection it was created on,
/// whose later leases reach the same socket. Whoever closes the connection first calls
/// <see cref="ShutDownAsync" />, which resets each unfinished stream and sends curl's closing GOAWAY.
/// </para>
/// <para>
/// Several transfers may run on it at once, each on a stream of its own, as curl multiplexes
/// <c>-Z</c> transfers (BL-717): every use of the frame layer holds one lock, a stream waits
/// for the connection's next bytes and for what it wrote to go out without it (<see cref="ReadAheadConnectionStream" />), so
/// a peer that takes nothing more is still heard (BL-7362), and whichever stream then reads a frame hands it to the stream it belongs to. A failure of the
/// connection itself is kept and given to every stream that reads after it; a GOAWAY that only
/// leaves some streams unprocessed fails those and lets the others finish (STD-522).
/// </para>
/// </remarks>
internal sealed class Http2Session : IHttpStreamSession, IConnectionSession
{
    /// <summary>
    /// The receive window curl grows each stream to right after its HEADERS: 10 MiB
    /// (nghttp2's <c>H2_STREAM_WINDOW_SIZE_MAX</c> in curl; measured, BL-817 Notes).
    /// </summary>
    internal const int StreamReceiveWindowSize = 10 * 1024 * 1024;

    /// <summary>
    /// Gets the receive window a stream is grown to: <see cref="StreamReceiveWindowSize" />, or half
    /// the <c>--limit-rate</c> when that is smaller (curl 8.18.0 sends 139265 = 204800 - 65535 for
    /// <c>--limit-rate 400k</c>; CGR-281).
    /// </summary>
    /// <param name="receiveBytesPerSecond">The receive rate, or <see langword="null" /> for none.</param>
    /// <returns>The window size in bytes.</returns>
    internal static int StreamReceiveWindowSizeFor(long? receiveBytesPerSecond) =>
        receiveBytesPerSecond is { } rate ? (int)Math.Min(StreamReceiveWindowSize, rate / 2) : StreamReceiveWindowSize;

    /// <summary>The debug data of curl's closing GOAWAY: <c>shutdown</c> and its terminating NUL (measured, BL-817 Notes).</summary>
    private static readonly byte[] ShutdownDebugData = "shutdown\0"u8.ToArray();

    /// <summary>
    /// The SETTINGS curl 8.18.0 sends once after an h2c upgrade, right before the first stream it
    /// opens on the connection, <c>000006 04 00 00000000 0004 00010000</c>: INITIAL_WINDOW_SIZE
    /// 65536 again (measured, BL-970 Notes).
    /// </summary>
    private static readonly Http2Frame UpgradedStreamSettings =
        Http2FrameFactory.CreateSettings([new(Http2SettingIdentifier.InitialWindowSize, Http2Connection.ClientInitialWindowSize)]);

    /// <summary>The bytes of <see cref="UpgradedStreamSettings" />, written as one.</summary>
    private static readonly byte[] UpgradedStreamSettingsFrame = Http2FrameCodec.Serialize(UpgradedStreamSettings);

    /// <summary>How long <see cref="ShutDownAsync" /> waits for the peer to take the closing frames, as long as ending a failed stream waits (ADR-1421).</summary>
    private static readonly TimeSpan ClosingLimit = TimeSpan.FromSeconds(1);

    private readonly TimeProvider timeProvider;

    private readonly HpackEncoder encoder = new();

    private readonly HpackDecoder decoder = new();

    private readonly SemaphoreSlim frameLock = new(1, 1);

    private readonly Dictionary<int, Http2StreamConnection> openStreams = [];

    private readonly ReadAheadConnectionStream incoming;

    private uint peerHeaderTableSize = HpackEncoder.DefaultMaximumTableSize;

    private bool isPrefaceSent;
    private bool isClosingGoAwaySkipped;
    private bool isPeerGone;
    private bool isUploadLeftUnfinished;

    private bool isUpgradeSettingsDue;
    private bool isUpgradedStreamOpened;

    private ExceptionDispatchInfo? connectionFailure;

    /// <summary>How many times a frame has been read from the connection; used only holding the frame lock.</summary>
    private long framesRead;

    /// <summary>
    /// Where the connection's own frames are logged: the log of the transfer that last opened a
    /// stream on the session, which a pooled session hands on to each transfer it carries (ADR-0345).
    /// </summary>
    private HttpFrameLog connectionLog = HttpFrameLog.Silent;

    /// <summary>Where the connection's <c>-v</c> lines go: the latest registered stream's, or <see langword="null" /> for none.</summary>
    private HttpStreamOpenedLines? connectionInfoLines;

    /// <summary>Completed once the server's first SETTINGS is read, or the session shuts down (<see cref="ConcurrentTransferLimitSettled" />).</summary>
    private readonly TaskCompletionSource limitSettled = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Completed once a stream has shut the connection down, so that the streams waiting for its next bytes,
    /// which may never come, take their failure at once (BL-7334).
    /// </summary>
    private readonly TaskCompletionSource connectionShutDown = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Initializes a new instance of the <see cref="Http2Session" /> class.</summary>
    /// <param name="connection">The connection; the handler keeps ownership.</param>
    /// <param name="isPushEnabled">
    /// Whether the connection takes server push (BL-2516): its preface sends SETTINGS_ENABLE_PUSH
    /// 1 and each PUSH_PROMISE is offered to its stream's <see cref="Http2StreamConnection.PushSink" />;
    /// without it the preface sends 0, as curl's does when no push callback is set.
    /// </param>
    /// <param name="timeProvider">The clock <see cref="ShutDownAsync" />'s limit runs on, or <see langword="null" /> for the system's.</param>
    public Http2Session(IConnection connection, bool isPushEnabled = false, TimeProvider? timeProvider = null)
    {
        this.timeProvider = timeProvider ?? TimeProvider.System;
        Connection = connection;
        incoming = new ReadAheadConnectionStream(connection);
        Frames = new Http2Connection(incoming) { IsPushEnabled = isPushEnabled };
    }

    /// <summary>
    /// Gets the <c>HTTP2-Settings</c> value an h2c upgrade request carries: the payload of the
    /// SETTINGS frame the preface sends (<see cref="Http2Connection.ClientSettings" />) in
    /// base64url with no padding, <c>AAMAAABkAAQAAQAAAAIAAAAA</c> as curl sends it (measured,
    /// BL-716 Notes).
    /// </summary>
    internal static string UpgradeSettings { get; } = System.Buffers.Text.Base64Url.EncodeToString(Http2FrameFactory.CreateSettings(Http2Connection.ClientSettings).Payload.Span);

    /// <summary>Gets the connection the session runs on.</summary>
    internal IConnection Connection { get; }

    /// <summary>Gets the frame layer; it is used only holding the session's frame lock.</summary>
    internal Http2Connection Frames { get; }

    /// <inheritdoc />
    public string VersionName => "HTTP/2";

    /// <summary>
    /// Gets a value indicating whether the connection can carry another request: neither side
    /// has sent a GOAWAY, the peer has not closed it, no write found the peer gone
    /// (<see cref="MarkPeerGone" />), and no transfer gave up on a write the peer was not taking.
    /// </summary>
    public bool AcceptsNewStreams => TakesResets && !incoming.IsWriteGivenUp;

    /// <summary>
    /// Gets a value indicating whether a stream that ends early is reset at once: neither side has sent a
    /// GOAWAY and the peer is still there. Unlike <see cref="AcceptsNewStreams" /> it stays true after a write
    /// was given up, since the streams that go on need the peer to know that one is over (BL-7234).
    /// </summary>
    internal bool TakesResets => Frames.PeerGoAway is null && !Frames.IsGoAwaySent && !Frames.IsClosedByPeer && !isPeerGone;

    /// <summary>Gets a value indicating whether a frame has arrived and waits to be read, so reading it does not wait for the peer.</summary>
    internal bool HasBufferedFrame => incoming.HasFrame;

    /// <summary>
    /// Gets how many transfers the connection carries at once: the peer's
    /// SETTINGS_MAX_CONCURRENT_STREAMS, unlimited until it sends one, or 0 once it takes no new
    /// stream (<see cref="AcceptsNewStreams" />), so a pool shares the connection between
    /// <c>-Z</c> transfers (BL-717).
    /// </summary>
    public int? ConcurrentTransferLimit => AcceptsNewStreams
        ? (int)Math.Min(Frames.PeerSettings.MaxConcurrentStreams ?? int.MaxValue, int.MaxValue)
        : 0;

    /// <summary>
    /// Gets a task that completes once the server's first SETTINGS has been read, so
    /// <see cref="ConcurrentTransferLimit" /> is its own MAX_CONCURRENT_STREAMS, or once the session
    /// shuts down. A pool shares the connection only after it, as curl 8.18.0 lets <c>-Z</c> transfers
    /// waiting to multiplex join only after its <c>notify MAX_CONCURRENT_STREAMS</c>: before it, every
    /// waiting transfer joined and opened a stream past the server's limit (measured, BL-6234 Notes).
    /// </summary>
    public Task ConcurrentTransferLimitSettled => limitSettled.Task;

    /// <summary>
    /// Creates the stream a request is sent and its response read on; nothing is sent until
    /// its head is written.
    /// </summary>
    /// <param name="scheme">The URL's scheme, sent as <c>:scheme</c>.</param>
    /// <param name="bodyLength">
    /// The request body's length, 0 when there is none, or <see langword="null" /> when it is
    /// unknown.
    /// </param>
    /// <param name="ignoresBody">Whether the request wants no body (<c>-I</c>): the response then ends at the first DATA frame after the final head without failing (BL-5391); DATA past the promised length also shuts the connection down (BL-5938).</param>
    /// <param name="openedLines">Reports curl's <c>-v</c> lines for the stream once its HEADERS are sent, or <see langword="null" /> for none.</param>
    /// <param name="diagnosticLog">The transfer's diagnostic log, which the stream's frames are written to, or <see langword="null" /> for none.</param>
    /// <param name="traceEvents">Where the <c>--trace-config http/2</c> lines go while the stream is the latest opened, or <see langword="null" /> for none.</param>
    /// <returns>The stream.</returns>
    public IHttpStreamConnection CreateStream(string scheme, long? bodyLength, bool ignoresBody, HttpStreamOpenedLines? openedLines = null, IDiagnosticLog? diagnosticLog = null, ITransferEvents? traceEvents = null) =>
        new Http2StreamConnection(this, scheme, bodyLength, openedLines, HttpFrameLog.For(diagnosticLog, VersionName), traceEvents is null ? null : new Http2FrameTrace(traceEvents)) { EndsAtFinalHead = ignoresBody };

    /// <summary>
    /// Makes <see cref="ShutDownAsync" /> send nothing, as curl closes a connection it gave up on after five refused streams without a GOAWAY (BL-3838).
    /// </summary>
    public void SkipClosingGoAway() => isClosingGoAwaySkipped = true;

    /// <summary>
    /// Records that the peer has gone: a GOAWAY that was due could not be written, so the
    /// connection takes no new stream (<see cref="AcceptsNewStreams" />), as if it had been sent.
    /// </summary>
    internal void MarkPeerGone() => isPeerGone = true;

    /// <summary>
    /// Records that a stream stopped waiting for its DATA to go out because the response had come: closing the connection
    /// does not wait for that DATA either. The connection still takes new streams, as curl 8.24.0 sends its next request on
    /// it (measured, BL-7362 Notes).
    /// </summary>
    internal void LeaveUploadUnfinished() => isUploadLeftUnfinished = true;

    /// <summary>Waits until a write is out; a caller that gives up on it leaves the connection taking no new stream (<see cref="AcceptsNewStreams" />).</summary>
    /// <param name="write">The write, such as <see cref="Http2QueuedData.GoneOut" />.</param>
    /// <param name="cancellationToken">Ends the wait, not the write.</param>
    /// <returns>A task that completes when the write has.</returns>
    internal Task WaitForWriteAsync(Task write, CancellationToken cancellationToken) => incoming.WaitForWriteAsync(write, cancellationToken);

    /// <summary>
    /// Resets each unfinished stream (<see cref="ResetUnfinishedStreamsAsync" />), then sends
    /// GOAWAY with NO_ERROR, last stream 0 and debug data <c>shutdown</c> and a NUL, as
    /// curl 8.18.0 does when it closes an HTTP/2 connection (measured, BL-817 and BL-5906 Notes); nothing
    /// when no preface went out, when a GOAWAY already has, after <see cref="SkipClosingGoAway" />, when the peer closed the
    /// connection, or while a write given up on, or an upload an answer ended, is still unfinished, which is then stopped, since the peer is not taking it and
    /// these writes could wait for ever (BL-6006). A connection that fails the write is closing anyway, so that is not an error.
    /// A peer that stops reading only now is waited for <see cref="ClosingLimit" /> on the session's
    /// <see cref="TimeProvider" />, the wait for the writes already in line included; the frames are then given up (BL-6036, ADR-1433).
    /// </summary>
    /// <param name="cancellationToken">Cancels the writes.</param>
    /// <returns>A task that completes when the frames are written or given up, or at once when none is due.</returns>
    public async ValueTask ShutDownAsync(CancellationToken cancellationToken)
    {
        _ = limitSettled.TrySetResult();
        using CancellationTokenSource limit = new(ClosingLimit, timeProvider);
        using CancellationTokenSource bounded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            await SendClosingFramesAsync(bounded.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            // The peer has stopped reading; the connection is closed without the rest.
        }
    }

    private async ValueTask SendClosingFramesAsync(CancellationToken cancellationToken)
    {
        await WaitForWritesInLineAsync(cancellationToken).ConfigureAwait(false);
        await frameLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!OwesClosingFrames)
            {
                return;
            }

            // curl writes no trace line for the GOAWAY it closes with: its transfer is over (BL-1167 Notes).
            Frames.FrameObserver = null;
            await ResetUnfinishedStreamsAsync(cancellationToken).ConfigureAwait(false);
            await Frames.SendGoAwayAsync(Http2ErrorCode.NoError, ShutdownDebugData, cancellationToken).ConfigureAwait(false);
            await WaitForWriteAsync(incoming.LastWrite, cancellationToken).ConfigureAwait(false);
            await Connection.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The transport is already gone; there is no one left to say goodbye to.
        }
        finally
        {
            _ = incoming.StopUnfinishedWrite();
            frameLock.Release();
        }
    }

    private bool OwesClosingFrames =>
        isPrefaceSent && !isClosingGoAwaySkipped && !Frames.IsGoAwaySent && !Frames.IsClosedByPeer && !incoming.IsWriteUnfinished;

    /// <summary>Waits for the writes already in line to go out or fail, unless one was given up or an upload was left unfinished.</summary>
    private async ValueTask WaitForWritesInLineAsync(CancellationToken cancellationToken)
    {
        if (incoming.IsWriteGivenUp || isUploadLeftUnfinished)
        {
            return;
        }

        await WaitForWriteAsync(incoming.LastWrite, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>
    /// Resets every stream whose response is unfinished with STREAM_CLOSED, lowest first, as curl
    /// resets the stream of a transfer that ends before it does, such as one <c>-m</c> aborts
    /// (measured, BL-5906 Notes). A response <c>-I</c> ended at a DATA frame is not reset, as curl
    /// sends no RST_STREAM then (measured, BL-5922 Notes). The frame lock is held here.
    /// </summary>
    private async ValueTask ResetUnfinishedStreamsAsync(CancellationToken cancellationToken)
    {
        foreach ((int streamId, Http2StreamConnection owner) in openStreams.Where(stream => !stream.Value.IsResponseEnded).OrderBy(stream => stream.Key))
        {
            await Frames.ResetStreamAsync(streamId, Http2ErrorCode.StreamClosed, cancellationToken).ConfigureAwait(false);
            owner.FrameLog.FrameSent("RST_STREAM", streamId, Http2StreamConnection.ResetPayloadLength);
        }
    }

    /// <summary>
    /// Sends the client preface if it has not gone yet, then opens a stream for
    /// <paramref name="receiver" /> and sends <paramref name="fields" /> on it as one header
    /// block. While as many streams are open as the peer's SETTINGS_MAX_CONCURRENT_STREAMS
    /// allows, it reads frames for the other streams until one closes, as nghttp2 holds a new
    /// stream back until it may open.
    /// </summary>
    /// <param name="receiver">The stream the response's frames are handed to.</param>
    /// <param name="fields">The request's header list.</param>
    /// <param name="isEndStream">Whether the request has no body.</param>
    /// <param name="cancellationToken">Cancels the writes.</param>
    /// <returns>The stream's identifier.</returns>
    /// <exception cref="InvalidOperationException">The frame layer can open no stream.</exception>
    internal async ValueTask<int> StartStreamAsync(Http2StreamConnection receiver, IReadOnlyList<HeaderField> fields, bool isEndStream, CancellationToken cancellationToken)
    {
        while (true)
        {
            int streamId = 0;
            Task headersOrRead;
            await frameLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (MayOpenStream())
                {
                    streamId = await OpenStreamAsync(receiver, fields, isEndStream, cancellationToken).ConfigureAwait(false);
                    headersOrRead = incoming.LastWrite;
                }
                else
                {
                    headersOrRead = BeginReadTowardsNextFrame(null, cancellationToken);
                }
            }
            finally
            {
                frameLock.Release();
            }

            if (streamId != 0)
            {
                await WaitForHeadersAsync(streamId, headersOrRead, cancellationToken).ConfigureAwait(false);
                return streamId;
            }

            await RouteNextFrameAsync(headersOrRead, null, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Waits until a stream's HEADERS are out. They still go out when the wait is cancelled, and the transfer giving up never
    /// learns the identifier to reset the stream by, so it is reset here, without waiting.
    /// </summary>
    private async Task WaitForHeadersAsync(int streamId, Task headers, CancellationToken cancellationToken)
    {
        Task goneOut = WaitForWriteAsync(headers, cancellationToken);
        await goneOut.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (goneOut.IsCanceled)
        {
            await QueueResetAsync(streamId, Http2ErrorCode.StreamClosed).ConfigureAwait(false);
        }

        // A server that answered before it refused the HEADERS has said why: its answer is read (BL-7569).
        if (goneOut.IsFaulted && await incoming.HasReceivedBytesAsync(cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        await goneOut.ConfigureAwait(false);
    }

    /// <summary>
    /// Sends the client preface and opens stream 1 for <paramref name="receiver" /> without
    /// sending anything on it: the stream an HTTP/1.1 request upgraded to h2c becomes, half
    /// closed by the client, whose response arrives on it (RFC 7540 section 3.2), as curl sends
    /// the preface once the <c>101</c> has arrived (measured, BL-716 Notes). Once the response
    /// ends the stream is closed, so later requests on the session open streams 3, 5, ... within
    /// the peer's concurrency limit (BL-866); the first of them is preceded by curl's
    /// post-upgrade SETTINGS (<see cref="UpgradedStreamSettingsFrame" />, BL-970).
    /// </summary>
    /// <param name="receiver">The stream the response's frames are handed to.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>The stream's identifier, 1.</returns>
    internal async ValueTask<int> StartUpgradedStreamAsync(Http2StreamConnection receiver, CancellationToken cancellationToken)
    {
        int streamId;
        Task preface;
        await frameLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            TraceFramesFor(receiver);
            Frames.ReturnsDataOfACutFrame = true;
            await Frames.SendPrefaceAsync(cancellationToken).ConfigureAwait(false);
            isPrefaceSent = true;
            isUpgradeSettingsDue = true;
            streamId = Register(Frames.OpenUpgradedStream(), receiver);
            await SendStreamWindowUpdateAsync(streamId, receiver.ReceiveBytesPerSecond, cancellationToken).ConfigureAwait(false);
            isUpgradedStreamOpened = true;
            preface = incoming.LastWrite;
        }
        finally
        {
            frameLock.Release();
        }

        try
        {
            await WaitForWriteAsync(preface, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // What the server sent behind its 101 is still to be read, whether or not it took the preface (BL-7569).
        }

        return streamId;
    }

    /// <summary>
    /// Sends curl's WINDOW_UPDATE for a new stream: one frame, as curl 8.24.0 (it sent the same increment twice up to 8.23.0; BL-6816, BL-6811 [416]). The increment is what takes the stream's
    /// window to <see cref="StreamReceiveWindowSize" /> from the initial size in force: the
    /// default 65535 until the peer acknowledges this client's SETTINGS, 65536 after, as
    /// nghttp2 counts it - 10420225 on the first stream of a prior-knowledge connection,
    /// 10420224 on the next (measured, BL-817 Notes). After an h2c upgrade the settings count as acknowledged once stream 1 is open, so later streams get 10420224 (CGR-277).
    /// Nothing is sent once the response's last frame has been read, since the stream may then be over.
    /// </summary>
    /// <param name="receiver">The stream whose window grows.</param>
    /// <param name="cancellationToken">Cancels the wait for the frame layer.</param>
    /// <returns>A task that completes when the frame is in line, without waiting for the peer to take it.</returns>
    internal async ValueTask GrowStreamReceiveWindowAsync(Http2StreamConnection receiver, CancellationToken cancellationToken)
    {
        await frameLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!receiver.IsLastFrameRead)
            {
                await SendStreamWindowUpdateAsync(receiver.StreamId, receiver.ReceiveBytesPerSecond, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            frameLock.Release();
        }
    }

    private async ValueTask SendStreamWindowUpdateAsync(int streamId, long? receiveBytesPerSecond, CancellationToken cancellationToken)
    {
        int initialWindowSize = Frames.IsClientSettingsAcknowledged || isUpgradedStreamOpened ? Http2Connection.ClientInitialWindowSize : Http2Settings.DefaultInitialWindowSize;
        int increment = StreamReceiveWindowSizeFor(receiveBytesPerSecond) - initialWindowSize;
        if (increment > 0)
        {
            await Frames.IncreaseStreamReceiveWindowAsync(streamId, increment, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Puts DATA on a stream in line within the flow-control windows (<see cref="Http2Connection.WriteDataAsync" />). When
    /// the windows cut it short the result says how many frames had been read by then, so <see cref="ReceiveAsync" /> starts no read for the
    /// stream once a later frame, which may have reopened the window, has been read (BL-6177).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="data">The bytes to send.</param>
    /// <param name="isEndStream">Whether the last byte sent ends the stream.</param>
    /// <param name="cancellationToken">Cancels the wait for the frame layer.</param>
    /// <returns>What was put in line; the peer may not have taken it yet.</returns>
    internal async ValueTask<Http2QueuedData> QueueDataAsync(int streamId, ReadOnlyMemory<byte> data, bool isEndStream, CancellationToken cancellationToken)
    {
        await frameLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            int length = await Frames.WriteDataAsync(streamId, data, isEndStream, cancellationToken).ConfigureAwait(false);
            bool isNoneQueued = length == 0 && !data.IsEmpty;
            return new Http2QueuedData(length, isNoneQueued ? Task.CompletedTask : incoming.LastWrite, length < data.Length ? framesRead : null);
        }
        finally
        {
            frameLock.Release();
        }
    }

    /// <summary>
    /// Resets a stream with <paramref name="errorCode" />. Behind a write that has not all gone out, the RST_STREAM is left to
    /// follow it without waiting: a peer that stopped reading would hold the wait up (BL-7156), and one that reads on must hear
    /// of it, as other transfers may share the connection (BL-7234).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="errorCode">The RST_STREAM error code.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the frame is written, or is left to follow an unfinished write.</returns>
    internal async ValueTask ResetStreamAsync(int streamId, Http2ErrorCode errorCode, CancellationToken cancellationToken)
    {
        Task reset;
        await frameLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            bool followsUnfinishedWrite = incoming.IsWriteUnfinished;
            _ = openStreams.Remove(streamId);
            await Frames.ResetStreamAsync(streamId, errorCode, cancellationToken).ConfigureAwait(false);
            reset = followsUnfinishedWrite ? Task.CompletedTask : incoming.LastWrite;
        }
        finally
        {
            frameLock.Release();
        }

        await WaitForWriteAsync(reset, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Puts an RST_STREAM in line without waiting for it, for a transfer that has ended already and has no use for its failure.</summary>
    private async Task QueueResetAsync(int streamId, Http2ErrorCode errorCode)
    {
        await frameLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        _ = openStreams.Remove(streamId);
        await Frames.ResetStreamAsync(streamId, errorCode, CancellationToken.None).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        frameLock.Release();
    }

    /// <summary>
    /// Returns without waiting when <paramref name="receiver" /> has already been handed a frame, or
    /// when a frame has been read since the windows cut its DATA short, so it can try that again.
    /// Otherwise waits for more of the connection's next frame, then, once it is whole and unless
    /// another stream has read it or handed <paramref name="receiver" /> a frame meanwhile, reads
    /// it and hands it to the stream it belongs to: the header blocks of every stream are decoded
    /// here, in the order they arrive, as HPACK requires, and frames for a stream no longer open
    /// are dropped. A reset of another stream goes to that stream while it is open, and is
    /// dropped after. A GOAWAY goes to each stream it leaves unprocessed.
    /// </summary>
    /// <param name="receiver">The stream reading, or <see langword="null" /> for none.</param>
    /// <param name="cancellationToken">Cancels the wait and the read; a frame not yet whole stays to be read.</param>
    /// <returns>A task that completes when a frame was read, or when there was none to read yet.</returns>
    /// <exception cref="Http2StreamResetException">The peer reset <paramref name="receiver" />'s stream.</exception>
    /// <exception cref="HttpTransferException">A header block did not decode (exit 16).</exception>
    internal async ValueTask ReceiveAsync(Http2StreamConnection? receiver, CancellationToken cancellationToken)
    {
        Task read;
        await frameLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            read = receiver is not null && HasCauseToLookAgain(receiver) ? Task.CompletedTask : BeginReadTowardsNextFrame(receiver, cancellationToken);
        }
        finally
        {
            frameLock.Release();
        }

        await RouteNextFrameAsync(read, receiver, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads and routes one frame that is buffered whole, as <see cref="ReceiveAsync" /> does, and never waits for the
    /// connection: a buffered frame the caller saw may have been taken by another stream since, and no more may ever come
    /// (BL-7469).
    /// </summary>
    /// <param name="receiver">The stream reading.</param>
    /// <param name="cancellationToken">Cancels the wait for the other streams' reads.</param>
    /// <returns>A task that completes when the frame was read, or at once when there is none.</returns>
    internal async ValueTask RouteBufferedFrameAsync(Http2StreamConnection receiver, CancellationToken cancellationToken)
    {
        await frameLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfConnectionFailed(receiver);
            if (incoming.HasFrame && !receiver.HasReceived)
            {
                await ReadAndRouteFrameAsync(receiver, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            frameLock.Release();
        }
    }

    // Called holding the lock. A WINDOW_UPDATE is handed to no stream, so a stream with refused DATA
    // is told by the count of frames read instead (BL-6177).
    private bool HasCauseToLookAgain(Http2StreamConnection receiver) =>
        receiver.HasReceived || (receiver.DataRefusedAtFrame is { } refusedAt && refusedAt != framesRead);

    // Called holding the lock. Frames are read only under it, so a read begun or joined under it
    // cannot miss the frame its caller is waiting for: no other stream can take that frame between
    // the caller's check and the wait (BL-6170).
    private Task BeginReadTowardsNextFrame(Http2StreamConnection? receiver, CancellationToken cancellationToken)
    {
        ThrowIfConnectionFailed(receiver);
        return incoming.ReadTowardsNextFrameAsync(cancellationToken);
    }

    // Called holding the lock. A stream handed something to take, such as the failure of a frame that names it,
    // takes that before it hears of the connection's failure.
    private void ThrowIfConnectionFailed(Http2StreamConnection? receiver)
    {
        if (receiver?.HasReceived != true)
        {
            connectionFailure?.Throw();
        }
    }

    // Waits for the read or the connection's shutting down, then routes the next frame unless another stream has read it
    // or has handed the receiver a frame meanwhile. A read that failed after the shutting down, such as a TLS server
    // closing on the GOAWAY without close_notify, is not the transfer's failure.
    private async ValueTask RouteNextFrameAsync(Task read, Http2StreamConnection? receiver, CancellationToken cancellationToken)
    {
        await Task.WhenAny(read, connectionShutDown.Task).ConfigureAwait(false);
        if (connectionFailure is null)
        {
            await ReportingSocketFailureAsync(read).ConfigureAwait(false);
        }

        await frameLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfConnectionFailed(receiver);
            if (incoming.HasFrameOrEnded && receiver?.HasReceived != true)
            {
                await ReadAndRouteFrameAsync(receiver, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            frameLock.Release();
        }
    }

    // A reset of a socket, under TLS or not, and a TLS connection closed without close_notify end as curl 8.24.0 ends
    // them, whether the server said nothing or sent SETTINGS, HEADERS or DATA first: its -v lines, and the connection
    // said to be left intact (measured, BL-7582, BL-7593, BL-7595). Only a reset refuses the write that follows.
    private async ValueTask ReportingSocketFailureAsync(Task read)
    {
        try
        {
            await read.ConfigureAwait(false);
        }
        catch (IOException failed) when (Connection.SocketHandle is not null && IsResetOrEndWithoutCloseNotify(failed))
        {
            HttpTransferException failure = HttpTransferException.OfReceiveFailure(failed);
            IReceiveFailureVerboseLines? backend = failed as IReceiveFailureVerboseLines;
            IReadOnlyList<string> backendLines = backend?.RefusedSendVerboseLines ?? [];
            string? reset = HttpTransferMessages.ResetReadFailure(failed);

            // A reset connection takes no GOAWAY, and trying to send one would trace its record after the transfer's end (BL-7604).
            isClosingGoAwaySkipped |= reset is not null;
            throw new HttpTransferException(failure.ExitCode, failure.Message)
            {
                OsErrno = failure.OsErrno,
                InfoLines = [.. failure.InfoLines, HttpTransferMessages.Http2SocketReceiveFailed],
                RefusedSendRecordHeader = backend?.RefusedSendRecordHeader,
                RefusedSendLines = reset is null ? backendLines : [HttpTransferMessages.SendFailureAfter(reset), .. backendLines],
                LeavesConnectionIntact = true,
            };
        }
    }

    private static bool IsResetOrEndWithoutCloseNotify(IOException failed) =>
        failed is MissingCloseNotifyException { IsEndWithoutCloseNotify: true } || HttpTransferMessages.ResetReadFailure(failed) is not null;

    private bool IsPlainSocket => !Connection.IsSecure && Connection.SocketHandle is not null;

    private bool MayOpenStream() =>
        Frames.OpenStreamCount < (Frames.PeerSettings.MaxConcurrentStreams ?? uint.MaxValue)
            || !AcceptsNewStreams;

    private async ValueTask<int> OpenStreamAsync(Http2StreamConnection receiver, IReadOnlyList<HeaderField> fields, bool isEndStream, CancellationToken cancellationToken)
    {
        // A server that answered on connect, or on the preface, and closed has said why, and a write to it would lose
        // what it said (BL-7569): what is already here is read first, and the preface and the HEADERS go in one write,
        // as curl sends them. Only on a plain socket: over TLS the first write may carry early data, and a connection on
        // no socket answers what is written to it.
        if (!isPrefaceSent && IsPlainSocket)
        {
            incoming.StartReading();
            incoming.HoldWrites();
        }

        try
        {
            return await OpenStreamWritingAsync(receiver, fields, isEndStream, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            incoming.SendHeldWrites();
        }
    }

    private async ValueTask<int> OpenStreamWritingAsync(Http2StreamConnection receiver, IReadOnlyList<HeaderField> fields, bool isEndStream, CancellationToken cancellationToken)
    {
        TraceFramesFor(receiver);
        if (!isPrefaceSent)
        {
            receiver.FrameTrace?.SessionCreated();
            Frames.ReturnsDataOfACutFrame = true;

            // Set before the write: one given up on still goes out, and must not go out twice (BL-7234).
            isPrefaceSent = true;
            await Frames.SendPrefaceAsync(cancellationToken).ConfigureAwait(false);
        }

        if (isUpgradeSettingsDue)
        {
            isUpgradeSettingsDue = false;
            Frames.ExpectSettingsAcknowledgement();
            await incoming.WriteAsync(UpgradedStreamSettingsFrame, cancellationToken).ConfigureAwait(false);
            receiver.FrameTrace?.FrameSent(UpgradedStreamSettings);
        }

        int streamId = Register(Frames.OpenStream(), receiver);
        receiver.ReportOpened(streamId, fields);
        byte[] headerBlock = Encode(fields);
        await Frames.WriteHeadersAsync(streamId, headerBlock, isEndStream, cancellationToken).ConfigureAwait(false);
        receiver.FrameLog.FrameSent("HEADERS", streamId, headerBlock.Length);
        return streamId;
    }

    /// <summary>
    /// Makes <paramref name="receiver" />'s <c>--trace-config http/2</c> trace the one every frame of
    /// the connection is reported to from now on, or none when its transfer traces nothing (BL-1167).
    /// </summary>
    private void TraceFramesFor(Http2StreamConnection receiver) => Frames.FrameObserver = receiver.FrameTrace;

    /// <summary>
    /// Registers <paramref name="receiver" /> as the owner of <paramref name="streamId" />, and
    /// makes its transfer's log the one the connection's own frames - the server's SETTINGS and
    /// GOAWAY - are written to from now on (ADR-0345).
    /// </summary>
    private int Register(int streamId, Http2StreamConnection receiver)
    {
        openStreams[streamId] = receiver;
        connectionLog = receiver.FrameLog;
        connectionInfoLines = receiver.OpenedLines;
        return streamId;
    }

    private async ValueTask ReadAndRouteFrameAsync(Http2StreamConnection? receiver, CancellationToken cancellationToken)
    {
        bool wasSettingsReceived = Frames.IsPeerSettingsReceived;
        bool wasGoAwayReceived = Frames.PeerGoAway is not null;
        framesRead++;
        Http2StreamFrame? frame;
        try
        {
            frame = await Frames.ReadFrameAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Http2StreamResetException reset) when (reset.StreamId != receiver?.StreamId)
        {
            HandOtherStreamsResetToItsOwner(reset);
            return;
        }
        catch (Http2StreamResetException reset)
        {
            _ = openStreams.Remove(reset.StreamId);
            receiver!.FrameLog.ResetReceived(reset);
            throw;
        }
        catch (Http2GoAwayException goAway) when (!goAway.EndsConnection)
        {
            HandTheGoAwayToUnprocessedStreams(goAway);
            return;
        }
        catch (Http2ProtocolException error) when (!wasSettingsReceived && error.ErrorCode == Http2ErrorCode.FrameSizeError)
        {
            // An HTTP/1.1 reply's first bytes read as a huge frame length; nghttp2 checks the
            // frame type first and curl gives exit 16 (upstream test1801, BL-3650). Only a
            // server that closes straight after its reply makes curl's exit 16 or 55 by race.
            HttpTransferException notHttp2 = NotHttp2();
            connectionFailure = ExceptionDispatchInfo.Capture(notHttp2);
            throw notHttp2;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            connectionFailure = ExceptionDispatchInfo.Capture(FailureForOtherStreams(exception));
            if (HandsUnfinishedHeadToReceiver(exception, receiver))
            {
                return;
            }

            ThrowSharedOutIfAProtocolError(exception, receiver);
            throw;
        }
        finally
        {

            LogPeerConnectionFrames(wasSettingsReceived, wasGoAwayReceived);
        }

        await RouteFrameReadAsync(frame, wasSettingsReceived, receiver, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Gives the stream that owns a reset the reader of another stream came across the reset itself.</summary>
    private void HandOtherStreamsResetToItsOwner(Http2StreamResetException reset)
    {
        if (openStreams.Remove(reset.StreamId, out Http2StreamConnection? owner))
        {
            owner.FrameLog.ResetReceived(reset);
            owner.TakeReset(reset);
        }
    }

    /// <summary>
    /// Hands a GOAWAY to each stream above its last stream ID, the reading one included, whose next read fails with it and
    /// whose request may then go again on a new connection; the streams it covers are read on to their end (STD-522).
    /// </summary>
    private void HandTheGoAwayToUnprocessedStreams(Http2GoAwayException goAway)
    {
        foreach ((int streamId, Http2StreamConnection owner) in openStreams.Where(stream => stream.Key % 2 == 1 && stream.Key > goAway.GoAway.LastStreamId).ToList())
        {
            _ = openStreams.Remove(streamId);
            owner.TakeGoAway(goAway);
        }
    }

    /// <summary>
    /// Routes a frame <see cref="ReadAndRouteFrameAsync" /> read: after checking the server's SETTINGS came first,
    /// a PUSH_PROMISE is offered to the push handler and any other frame goes to the stream it belongs to.
    /// </summary>
    private async ValueTask RouteFrameReadAsync(Http2StreamFrame? frame, bool wasSettingsReceived, Http2StreamConnection? receiver, CancellationToken cancellationToken)
    {
        await RejectUnlessSettingsCameFirstAsync(wasSettingsReceived, cancellationToken).ConfigureAwait(false);
        if (frame is null)
        {
            return;
        }

        IReadOnlyList<HeaderField>? fields;
        try
        {
            fields = await DecodeHeaderBlockAsync(frame, receiver, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpTransferException failure) when (HandsHeadBeforeFailureToReceiver(frame, failure, receiver))
        {
            return;
        }

        if (frame.Type == Http2FrameType.PushPromise)
        {
            await OfferPushAsync(frame, fields!, cancellationToken).ConfigureAwait(false);
            return;
        }

        Route(frame, fields);
    }

    /// <summary>
    /// For a header block the connection gave up on - too many CONTINUATION frames - gives the stream it
    /// belongs to the fields decoded before the failure, as nghttp2 has handed them to curl's callbacks
    /// by then (BL-6517), and tells whether that stream is <paramref name="receiver" />: its read then
    /// returns, and its next read reports the failure after the head.
    /// </summary>
    private bool HandsUnfinishedHeadToReceiver(Exception exception, Http2StreamConnection? receiver)
    {
        if (exception is not Http2ProtocolException { UnfinishedHeaderBlock.IsEmpty: false } error
            || !openStreams.TryGetValue(error.UnfinishedHeaderBlockStreamId, out Http2StreamConnection? owner))
        {
            return false;
        }

        owner.TakeUnfinishedHead(error, decoder.DecodeWholeFields(error.UnfinishedHeaderBlock.Span));
        return owner == receiver;
    }

    /// <summary>
    /// Gives what a stream the session hands nothing fails with: for a protocol error, curl's framing layer message
    /// and not the reader's (BL-7236); any other failure as it is.
    /// </summary>
    private static Exception FailureForOtherStreams(Exception exception) =>
        exception is Http2ProtocolException { ReceiveError: Http2ReceiveError.None } ? Http2StreamConnection.FailureOfAnotherStreamsConnectionError() : exception;

    /// <summary>
    /// Throws the reader's share of a protocol error (<see cref="ShareOutProtocolError" />); returns for any other
    /// failure, which the reader throws as it is.
    /// </summary>
    private void ThrowSharedOutIfAProtocolError(Exception exception, Http2StreamConnection? receiver)
    {
        if (exception is Http2ProtocolException { UnfinishedHeaderBlock.IsEmpty: true, ReceiveError: Http2ReceiveError.None } error)
        {
            throw ShareOutProtocolError(error, receiver);
        }
    }

    /// <summary>
    /// Shares out a protocol error among the streams as curl does (measured with curl 8.24.0, BL-7236 Notes): a
    /// stream an invalid frame names gets that frame's message, the first unfinished one that nghttp2 shuts the
    /// connection down, and every other one the framing layer's. A reader still waiting to open its stream is left
    /// the error itself (not measured).
    /// </summary>
    /// <param name="error">What failed the connection.</param>
    /// <param name="receiver">The stream reading, or <see langword="null" />.</param>
    /// <returns>What the reader throws.</returns>
    private Exception ShareOutProtocolError(Http2ProtocolException error, Http2StreamConnection? receiver)
    {
        Http2StreamConnection? named = StreamNamedBy(error);
        Exception readersFailure = receiver is null ? error : ReadersShareOfProtocolError(error, named, receiver);
        if (named != receiver)
        {
            named?.TakeConnectionFailure(Http2StreamConnection.ConnectionErrorOf(error));
        }

        return readersFailure;
    }

    /// <summary>
    /// Gives what <paramref name="receiver" /> fails with for a protocol error, handing the first unfinished stream
    /// nghttp2's shutting down unless the frame names that stream, whose message is then the frame's own.
    /// </summary>
    private Exception ReadersShareOfProtocolError(Http2ProtocolException error, Http2StreamConnection? named, Http2StreamConnection receiver)
    {
        Exception othersFailure = named is not null && named == FirstUnfinishedStream()
            ? Http2StreamConnection.FailureOfAnotherStreamsConnectionError()
            : HandShutDownToTheFirstStream(error.ErrorCode, receiver);
        return named == receiver ? error : othersFailure;
    }

    private Http2StreamConnection? StreamNamedBy(Http2ProtocolException error) =>
        error.InvalidFrame is { } frame && openStreams.TryGetValue(frame.StreamId, out Http2StreamConnection? named) ? named : null;

    private Http2StreamConnection? FirstUnfinishedStream() =>
        openStreams.Where(stream => !stream.Value.IsResponseEnded).OrderBy(stream => stream.Key).Select(stream => stream.Value).FirstOrDefault();

    /// <summary>
    /// Gives <c>nghttp2 shuts down connection</c> to the first unfinished stream, the transfer curl gives it to, and
    /// what the reader then fails with: that message when it is the first, else the framing layer's.
    /// </summary>
    private HttpTransferException HandShutDownToTheFirstStream(Http2ErrorCode errorCode, Http2StreamConnection? receiver)
    {
        HttpTransferException shutDown = new(CurlExitCode.Http2, HttpTransferMessages.Http2ShutsDownConnection(errorCode));
        Http2StreamConnection? first = FirstUnfinishedStream();
        if (first is null || first == receiver)
        {
            return shutDown;
        }

        first.TakeConnectionFailure(shutDown);
        return Http2StreamConnection.FailureOfAnotherStreamsConnectionError();
    }

    /// <summary>
    /// For a HEADERS block that did not decode - a field over nghttp2's 65536-byte limit - gives its
    /// stream the whole fields before the bad one, as nghttp2 has handed them to curl's callbacks by
    /// then, so <c>%{http_code}</c> reports the <c>:status</c> (BL-6577), and tells whether that stream is
    /// <paramref name="receiver" />: its read then returns, and its next read reports the failure after the head.
    /// </summary>
    private bool HandsHeadBeforeFailureToReceiver(Http2StreamFrame frame, HttpTransferException failure, Http2StreamConnection? receiver)
    {
        if (frame.Type != Http2FrameType.Headers || !openStreams.TryGetValue(frame.StreamId, out Http2StreamConnection? owner))
        {
            return false;
        }

        owner.TakeHeadBeforeFailure(failure, decoder.DecodeWholeFields(frame.Content.Span));
        return owner == receiver;
    }

    /// <summary>
    /// Closes the connection for DATA on a stream that has had no response head, as nghttp2 does (STD-481,
    /// measured with curl 8.24.0): GOAWAY PROTOCOL_ERROR, last stream 0, with the debug data
    /// <c>DATA: stream not opened</c>, and the failure, exit 16; every later read of the connection throws the framing
    /// layer's (BL-7236), and every stream waiting for the connection's next bytes stops waiting (BL-7334).
    /// </summary>
    /// <returns>The failure to throw.</returns>
    internal async ValueTask<HttpTransferException> ShutDownForDataOnUnopenedStreamAsync(Http2StreamConnection receiver, CancellationToken cancellationToken)
    {
        HttpTransferException failure = HandShutDownToTheFirstStream(Http2ErrorCode.ProtocolError, receiver);
        connectionFailure = ExceptionDispatchInfo.Capture(Http2StreamConnection.FailureOfAnotherStreamsConnectionError());
        await Frames.SendGoAwayAsync(Http2ErrorCode.ProtocolError, "DATA: stream not opened"u8.ToArray(), cancellationToken).ConfigureAwait(false);

        _ = connectionShutDown.TrySetResult();
        return failure;
    }

    /// <summary>
    /// Decodes the header block of a HEADERS or PUSH_PROMISE frame, or gives <see langword="null" /> for any
    /// other frame. A block that does not decode closes the connection with GOAWAY COMPRESSION_ERROR and no
    /// debug data, as nghttp2 does after a failed inflate (CGR-280), and fails the transfer with exit 16.
    /// </summary>
    private async ValueTask<IReadOnlyList<HeaderField>?> DecodeHeaderBlockAsync(Http2StreamFrame frame, Http2StreamConnection? receiver, CancellationToken cancellationToken)
    {
        if (frame.Type is not (Http2FrameType.Headers or Http2FrameType.PushPromise))
        {
            return null;
        }

        try
        {
            return decoder.Decode(frame.Content.Span);
        }
        catch (HpackDecodingException)
        {
            HttpTransferException failure = HandShutDownToTheFirstStream(Http2ErrorCode.CompressionError, receiver);
            connectionFailure = ExceptionDispatchInfo.Capture(Http2StreamConnection.FailureOfAnotherStreamsConnectionError());
            await Frames.SendGoAwayAsync(Http2ErrorCode.CompressionError, cancellationToken).ConfigureAwait(false);

            throw failure;
        }
    }

    /// <summary>
    /// Gives the failure of a server that does not speak HTTP/2, with the two lines curl 8.24.0 writes under <c>-v</c>
    /// before it closes the connection (measured, BL-7569).
    /// </summary>
    private static HttpTransferException NotHttp2() => new(CurlExitCode.Http2, HttpTransferMessages.Http2SettingsExpected)
    {
        InfoLines = [HttpTransferMessages.Http2SettingsExpected, HttpTransferMessages.Http2ShutsDownConnection(Http2ErrorCode.ProtocolError)],
    };

    /// <summary>
    /// Fails the connection when the server's first frame was not its SETTINGS - HEADERS, DATA,
    /// PING or even a SETTINGS acknowledgement - as nghttp2's preface check does (RFC 9113 3.4,
    /// CGR-139): curl 8.18.0 sends GOAWAY PROTOCOL_ERROR with the debug data <c>SETTINGS expected</c>
    /// and exits 16. A peer that closed before any frame is left to the read that sees the close.
    /// </summary>
    private async ValueTask RejectUnlessSettingsCameFirstAsync(bool wasSettingsReceived, CancellationToken cancellationToken)
    {
        if (wasSettingsReceived || Frames.IsPeerSettingsReceived || Frames.IsClosedByPeer)
        {
            return;
        }

        HttpTransferException notHttp2 = NotHttp2();
        connectionFailure = ExceptionDispatchInfo.Capture(notHttp2);
        await Frames.SendGoAwayAsync(Http2ErrorCode.ProtocolError, "SETTINGS expected"u8.ToArray(), cancellationToken).ConfigureAwait(false);

        throw notHttp2;
    }

    /// <summary>
    /// Offers a PUSH_PROMISE to the push sink of the stream it came on (BL-2516), as curl 8.22.0's
    /// <c>push_promise</c> offers it to the push callback: a taken push's stream is routed like any
    /// other, read through the <see cref="Http2PushedResponse" /> the sink was given; a push the sink
    /// refuses, or one on a stream whose transfer has no sink, is reset with CANCEL. The header block
    /// was decoded before this either way, so the HPACK context stays in step.
    /// </summary>
    private async ValueTask OfferPushAsync(Http2StreamFrame promise, IReadOnlyList<HeaderField> fields, CancellationToken cancellationToken)
    {
        if (openStreams.TryGetValue(promise.StreamId, out Http2StreamConnection? parent) && parent.PushSink is { } sink)
        {
            Http2StreamConnection pushed = new(this, string.Empty, bodyLength: 0, frameLog: parent.FrameLog);
            pushed.AdoptPromised(promise.PromisedStreamId);
            if (sink.TryAcceptPush(PushedHeaderLines(fields), new Http2PushedResponse(pushed)))
            {
                openStreams[promise.PromisedStreamId] = pushed;
                return;
            }
        }

        // The frame lock is held here, so the reset goes to the frame layer directly.
        await Frames.ResetStreamAsync(promise.PromisedStreamId, Http2ErrorCode.Cancel, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gives a promised request's fields as curl's <c>h2_pushed_hdr</c> list holds them: one
    /// <c>name:value</c> string per field, in order, made by <c>curl_maprintf("%s:%s", name, value)</c>.
    /// </summary>
    private static string[] PushedHeaderLines(IReadOnlyList<HeaderField> fields) =>
        [.. fields.Select(static field => $"{field.Name}:{field.Value}")];

    /// <summary>
    /// Logs the server's first SETTINGS and its GOAWAY when the frame just read brought them;
    /// the frame layer applies both itself, so their arrival shows as a change of its state.
    /// </summary>
    private void LogPeerConnectionFrames(bool wasSettingsReceived, bool wasGoAwayReceived)
    {
        if (!wasSettingsReceived && Frames.IsPeerSettingsReceived)
        {
            connectionLog.SettingsReceived(Frames.PeerSettings);
            _ = limitSettled.TrySetResult();
        }

        if (!wasGoAwayReceived && Frames.PeerGoAway is { } goAway)
        {
            connectionLog.GoAwayReceived(goAway);
            connectionInfoLines?.GoAwayReceived(goAway);
        }
    }

    private void Route(Http2StreamFrame frame, IReadOnlyList<HeaderField>? fields)
    {
        if (!openStreams.TryGetValue(frame.StreamId, out Http2StreamConnection? owner))
        {
            return;
        }

        owner.FrameLog.FrameReceived(frame.Type.ToString().ToUpperInvariant(), frame.StreamId, frame.Content.Length);
        owner.Take(frame, fields);
        if (frame.IsEndStream)
        {
            owner.IsLastFrameRead = true;
            _ = openStreams.Remove(frame.StreamId);
            owner.FrameTrace?.StreamClosed(frame.StreamId);
        }
    }

    /// <summary>
    /// Encodes a header list, first taking a SETTINGS_HEADER_TABLE_SIZE the peer changed since
    /// the last block, so the block opens with the size update it calls for.
    /// </summary>
    private byte[] Encode(IReadOnlyList<HeaderField> fields)
    {
        uint headerTableSize = Frames.PeerSettings.HeaderTableSize;
        if (headerTableSize != peerHeaderTableSize)
        {
            encoder.SetPeerMaximumTableSize((int)Math.Min(headerTableSize, int.MaxValue));
            peerHeaderTableSize = headerTableSize;
        }

        return encoder.Encode(fields);
    }
}
