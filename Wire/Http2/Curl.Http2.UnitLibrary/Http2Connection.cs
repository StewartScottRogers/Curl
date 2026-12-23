using System.Buffers;

namespace Curl.Http2;

/// <summary>
/// The client end of one HTTP/2 connection (RFC 9113) over a byte stream the caller owns:
/// in production the <c>IConnection</c>'s stream, handed in by the HTTP handler. It sends
/// the connection preface with the SETTINGS and WINDOW_UPDATE curl 8.21.0's library sends,
/// allocates client stream identifiers, splits header blocks and bodies into frames,
/// answers SETTINGS and PING, tracks every flow-control window, and turns GOAWAY,
/// RST_STREAM and protocol errors into typed exceptions.
/// </summary>
/// <remarks>
/// One caller at a time: reads and writes are not synchronized with each other.
/// Sending DATA never waits for window: <see cref="WriteDataAsync" /> sends what the
/// windows allow and returns the count, and the caller reads frames (which applies the
/// peer's WINDOW_UPDATE) before sending the rest. Receive windows are topped back up with
/// WINDOW_UPDATE once half of one is used, as nghttp2 does.
/// </remarks>
public sealed class Http2Connection
{
    /// <summary>The SETTINGS_INITIAL_WINDOW_SIZE this client advertises: each stream's receive window.</summary>
    public const int ClientInitialWindowSize = 65536;

    /// <summary>
    /// The connection-level WINDOW_UPDATE sent with the preface. It grows the connection's
    /// receive window from 65535 to 1,048,576,000 bytes (1000 MiB), as measured from curl.
    /// </summary>
    public const int ClientConnectionWindowIncrement = 1048510465;

    /// <summary>
    /// The most CONTINUATION frames one header block may take, against CONTINUATION floods:
    /// nghttp2's default (NGHTTP2_DEFAULT_MAX_CONTINUATIONS), which curl's library uses.
    /// </summary>
    public const int MaximumContinuationFrames = 8;

    /// <summary>
    /// The most entries one SETTINGS frame may carry, against SETTINGS floods: nghttp2's
    /// default (NGHTTP2_DEFAULT_MAX_SETTINGS), which curl's library uses. A frame with more
    /// ends the connection with ENHANCE_YOUR_CALM before any of its settings is applied.
    /// </summary>
    public const int MaximumSettingsEntries = 32;

    /// <summary>
    /// The most acknowledgements (PING and SETTINGS) the peer may make this endpoint owe, one after another
    /// with no other frame between, against acknowledgement floods: nghttp2's default
    /// (<c>NGHTTP2_DEFAULT_MAX_OBQ_FLOOD_ITEM</c>, 1000), which curl's library uses. nghttp2 counts the
    /// acknowledgements it has queued and not yet written; this endpoint writes each at once, so it counts the
    /// frames that would have queued them.
    /// </summary>
    public const int MaximumAcknowledgementsOwed = 1000;

    private static readonly byte[] ClientPrefaceBytes = "PRI * HTTP/2.0\r\n\r\nSM\r\n\r\n"u8.ToArray();

    /// <summary>The debug data of nghttp2's GOAWAY for a PUSH_PROMISE with push disabled, with no NUL (BL-3912 Notes).</summary>
    private static readonly byte[] PushDisabledDebugData = "PUSH_PROMISE: push disabled"u8.ToArray();

    /// <summary>SETTINGS_ENABLE_CONNECT_PROTOCOL's identifier (RFC 8441).</summary>
    private const Http2SettingIdentifier EnableConnectProtocol = (Http2SettingIdentifier)8;

    private bool isConnectProtocolEnabled;

    /// <summary>The SETTINGS sent and not yet acknowledged; the preface's from the start.</summary>
    private int settingsAwaitingAcknowledgement = 1;

    private readonly Stream stream;
    private readonly Dictionary<int, Http2Stream> streams = [];
    private readonly Dictionary<int, Http2ErrorCode> streamsResetByPeer = [];
    private long nextStreamId;
    private readonly int streamReceiveWindowSize;
    private long connectionReceiveWindowTarget;
    private PendingHeaderBlock? pendingHeaderBlock;
    private int highestStartedStreamId;
    private int highestPromisedStreamId;
    private int acknowledgementsOwed;
    private Http2ProtocolException? connectionError;

    /// <summary>
    /// Initializes a new instance of the <see cref="Http2Connection" /> class.
    /// </summary>
    /// <param name="stream">The connection's byte stream; the caller keeps ownership.</param>
    public Http2Connection(Stream stream)
        : this(stream, 1, Http2Settings.DefaultInitialWindowSize, ClientInitialWindowSize)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Http2Connection" /> class whose first
    /// stream is <paramref name="firstStreamId" /> and whose receive windows start smaller
    /// than any frame, so tests can reach identifier exhaustion and window overruns.
    /// </summary>
    internal Http2Connection(Stream stream, long firstStreamId, int connectionReceiveWindowSize, int streamReceiveWindowSize)
    {
        ArgumentNullException.ThrowIfNull(stream);
        this.stream = stream;
        nextStreamId = firstStreamId;
        ConnectionReceiveWindow = new Http2FlowControlWindow(connectionReceiveWindowSize);
        connectionReceiveWindowTarget = connectionReceiveWindowSize;
        this.streamReceiveWindowSize = streamReceiveWindowSize;
    }

    /// <summary>Gets the client connection preface (RFC 9113 section 3.4).</summary>
    public static ReadOnlyMemory<byte> ClientPreface => ClientPrefaceBytes;

    /// <summary>
    /// Gets the SETTINGS a connection without push sends with the preface, in curl's order:
    /// MAX_CONCURRENT_STREAMS 100, INITIAL_WINDOW_SIZE 65536, ENABLE_PUSH 0.
    /// </summary>
    public static IReadOnlyList<Http2Setting> ClientSettings { get; } =
    [
        new(Http2SettingIdentifier.MaxConcurrentStreams, 100),
        new(Http2SettingIdentifier.InitialWindowSize, ClientInitialWindowSize),
        new(Http2SettingIdentifier.EnablePush, 0),
    ];

    /// <summary>
    /// Gets the SETTINGS a connection with push sends with the preface: <see cref="ClientSettings" />
    /// with ENABLE_PUSH 1, as curl sends when its multi handle has a push callback.
    /// </summary>
    public static IReadOnlyList<Http2Setting> PushEnabledClientSettings { get; } =
    [
        new(Http2SettingIdentifier.MaxConcurrentStreams, 100),
        new(Http2SettingIdentifier.InitialWindowSize, ClientInitialWindowSize),
        new(Http2SettingIdentifier.EnablePush, 1),
    ];

    /// <summary>
    /// Gets whether this connection accepts server push (BL-2515): it advertises
    /// SETTINGS_ENABLE_PUSH 1 and returns each PUSH_PROMISE from <see cref="ReadFrameAsync" />
    /// instead of failing the connection with PROTOCOL_ERROR.
    /// </summary>
    public bool IsPushEnabled { get; init; }

    /// <summary>
    /// Gets the SETTINGS <see cref="SendPrefaceAsync" /> sends: <see cref="PushEnabledClientSettings" />
    /// when <see cref="IsPushEnabled" />, else <see cref="ClientSettings" />.
    /// </summary>
    public IReadOnlyList<Http2Setting> Settings => IsPushEnabled ? PushEnabledClientSettings : ClientSettings;

    /// <summary>Gets the peer's SETTINGS as applied so far.</summary>
    public Http2Settings PeerSettings { get; } = new();

    /// <summary>Gets how many DATA bytes the connection may still send.</summary>
    public Http2FlowControlWindow ConnectionSendWindow { get; } = new(Http2Settings.DefaultInitialWindowSize);

    /// <summary>Gets how many DATA bytes the peer may still send on the connection.</summary>
    public Http2FlowControlWindow ConnectionReceiveWindow { get; }

    /// <summary>Gets whether the peer's first SETTINGS has arrived (and been acknowledged).</summary>
    public bool IsPeerSettingsReceived { get; private set; }

    /// <summary>Gets whether the peer has acknowledged <see cref="Settings" />.</summary>
    public bool IsClientSettingsAcknowledged { get; private set; }

    /// <summary>Gets the GOAWAY the peer sent, or <see langword="null" /> if none.</summary>
    public Http2GoAwayPayload? PeerGoAway { get; private set; }

    /// <summary>Gets whether a read found the peer had closed the connection between frames.</summary>
    public bool IsClosedByPeer { get; private set; }

    /// <summary>
    /// Gets whether this endpoint has written a GOAWAY: after a protocol error the peer
    /// committed, or through <see cref="SendGoAwayAsync(Http2ErrorCode, ReadOnlyMemory{byte}, CancellationToken)" />.
    /// </summary>
    public bool IsGoAwaySent { get; private set; }

    /// <summary>
    /// Gets how many client streams are open or half closed; a closed or reset stream is
    /// forgotten. Streams the server reserved with PUSH_PROMISE are counted apart, in
    /// <see cref="PushedStreamCount" />, and never against the peer's SETTINGS_MAX_CONCURRENT_STREAMS.
    /// </summary>
    public int OpenStreamCount => streams.Count - PushedStreamCount;

    /// <summary>Gets how many streams the server reserved with PUSH_PROMISE are still open.</summary>
    public int PushedStreamCount => streams.Keys.Count(static streamId => streamId % 2 == 0);

    /// <summary>
    /// Gets or sets whether a DATA frame the peer's close cuts off is returned with the bytes that
    /// arrived, the next read then finding the connection closed, as curl writes them (STD-569).
    /// Off, it is an <see cref="Http2TruncatedFrameException" />, as any other cut frame is.
    /// </summary>
    public bool ReturnsDataOfACutFrame { get; set; }

    /// <summary>
    /// Gets or sets who is told of each frame written or read (BL-1167), or <see langword="null" />
    /// for no one. A HEADERS block's CONTINUATION frames are reported too, one by one.
    /// </summary>
    public IHttp2FrameObserver? FrameObserver { get; set; }

    /// <summary>
    /// Counts a SETTINGS the caller wrote to the stream itself, after the preface's, so the peer's
    /// acknowledgement of it is taken.
    /// </summary>
    public void ExpectSettingsAcknowledgement() => settingsAwaitingAcknowledgement++;

    /// <summary>
    /// Sends the client preface, <see cref="Settings" /> and the connection
    /// WINDOW_UPDATE of <see cref="ClientConnectionWindowIncrement" />, in one write.
    /// </summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the preface is written.</returns>
    public async Task SendPrefaceAsync(CancellationToken cancellationToken)
    {
        var settings = Http2FrameFactory.CreateSettings(Settings);
        var windowUpdate = Http2FrameFactory.CreateWindowUpdate(0, ClientConnectionWindowIncrement);
        byte[] bytes =
        [
            .. ClientPrefaceBytes,
            .. Http2FrameCodec.Serialize(settings),
            .. Http2FrameCodec.Serialize(windowUpdate),
        ];

        // Counted before the write: a caller that gives up on the write may leave it to finish (ADR-1824).
        _ = ConnectionReceiveWindow.TryAdjust(ClientConnectionWindowIncrement);
        connectionReceiveWindowTarget = ConnectionReceiveWindow.Size;
        await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        ReportSent([settings, windowUpdate]);
    }

    /// <summary>
    /// Allocates the next client stream identifier (1, 3, 5, …) and opens that stream.
    /// Nothing is sent until <see cref="WriteHeadersAsync" />.
    /// </summary>
    /// <returns>The stream identifier.</returns>
    /// <exception cref="InvalidOperationException">
    /// The connection failed, the peer sent GOAWAY, the identifiers are exhausted, or the
    /// peer's SETTINGS_MAX_CONCURRENT_STREAMS is reached.
    /// </exception>
    public int OpenStream()
    {
        ThrowIfFailed();
        if (PeerGoAway is not null)
        {
            throw new InvalidOperationException("The peer sent GOAWAY; no new HTTP/2 stream may be opened.");
        }

        if (nextStreamId > int.MaxValue)
        {
            throw new InvalidOperationException("The HTTP/2 stream identifiers are exhausted; a new connection is needed.");
        }

        if (OpenStreamCount >= PeerSettings.MaxConcurrentStreams)
        {
            throw new InvalidOperationException($"The peer allows {PeerSettings.MaxConcurrentStreams} concurrent HTTP/2 streams, and that many are open.");
        }

        var streamId = (int)nextStreamId;
        nextStreamId += 2;
        streams[streamId] = new Http2Stream(PeerSettings.InitialWindowSize, streamReceiveWindowSize);
        return streamId;
    }

    /// <summary>
    /// Opens the stream an HTTP/1.1 request upgraded to h2c becomes: the next identifier, 1 on
    /// a new connection, half closed by this endpoint, since the request went out as HTTP/1.1
    /// (RFC 7540 section 3.2). The stream is
    /// forgotten once the peer ends it, so it no longer counts against the peer's
    /// SETTINGS_MAX_CONCURRENT_STREAMS.
    /// </summary>
    /// <returns>The stream identifier.</returns>
    /// <exception cref="InvalidOperationException">
    /// The stream cannot be opened, for the reasons <see cref="OpenStream" /> gives.
    /// </exception>
    public int OpenUpgradedStream()
    {
        var streamId = OpenStream();
        streams[streamId].IsLocalEnded = true;
        return streamId;
    }

    /// <summary>
    /// Returns how many DATA bytes may be sent on a stream now: the smaller of its window and
    /// the connection's.
    /// </summary>
    /// <param name="streamId">An open stream.</param>
    /// <returns>The byte count, 0 when either window is used up.</returns>
    /// <exception cref="InvalidOperationException">The stream is not open.</exception>
    public int GetAvailableSendWindow(int streamId) =>
        Math.Min(ConnectionSendWindow.Available, GetOpenStream(streamId).SendWindow.Available);

    /// <summary>
    /// Sends a header block as one HEADERS frame and as many CONTINUATION frames as the
    /// peer's SETTINGS_MAX_FRAME_SIZE requires, in one write so nothing comes between them.
    /// </summary>
    /// <param name="streamId">A stream this endpoint has not ended.</param>
    /// <param name="headerBlock">The HPACK-encoded header block.</param>
    /// <param name="isEndStream">Whether to end the stream: no body follows.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the frames are written.</returns>
    /// <exception cref="InvalidOperationException">
    /// The stream is not open, this endpoint already ended it, or a stream with a higher
    /// identifier has already started, which RFC 9113 section 5.1.1 forbids.
    /// </exception>
    public async Task WriteHeadersAsync(int streamId, ReadOnlyMemory<byte> headerBlock, bool isEndStream, CancellationToken cancellationToken)
    {
        var sendingStream = GetSendingStream(streamId);
        if (!sendingStream.IsHeadersSent && streamId < highestStartedStreamId)
        {
            throw new InvalidOperationException($"HTTP/2 stream {streamId} cannot start after stream {highestStartedStreamId} has.");
        }

        var maximumFrameSize = PeerSettings.MaxFrameSize;
        var fragment = headerBlock[..Math.Min(maximumFrameSize, headerBlock.Length)];
        var remaining = headerBlock[fragment.Length..];
        List<Http2Frame> frames = [Http2FrameFactory.CreateHeaders(streamId, fragment, isEndStream, remaining.IsEmpty)];
        while (!remaining.IsEmpty)
        {
            fragment = remaining[..Math.Min(maximumFrameSize, remaining.Length)];
            remaining = remaining[fragment.Length..];
            frames.Add(Http2FrameFactory.CreateContinuation(streamId, fragment, remaining.IsEmpty));
        }

        await WriteFramesAsync(frames, cancellationToken).ConfigureAwait(false);
        sendingStream.IsHeadersSent = true;
        highestStartedStreamId = Math.Max(highestStartedStreamId, streamId);
        EndLocally(streamId, sendingStream, isEndStream);
    }

    /// <summary>
    /// Sends as much of <paramref name="data" /> as the stream's and the connection's
    /// windows allow, in DATA frames no larger than the peer's SETTINGS_MAX_FRAME_SIZE.
    /// END_STREAM is set only when all of it went.
    /// </summary>
    /// <param name="streamId">A stream this endpoint has not ended.</param>
    /// <param name="data">The body bytes; empty with <paramref name="isEndStream" /> sends an empty DATA ending the stream.</param>
    /// <param name="isEndStream">Whether this is the end of the body.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>How many bytes were sent; the caller sends the rest once the peer grows the window.</returns>
    /// <exception cref="InvalidOperationException">The stream is not open, its HEADERS has not been sent, or this endpoint already ended it.</exception>
    public async Task<int> WriteDataAsync(int streamId, ReadOnlyMemory<byte> data, bool isEndStream, CancellationToken cancellationToken)
    {
        var sendingStream = GetSendingStream(streamId);
        if (!sendingStream.IsHeadersSent)
        {
            throw new InvalidOperationException($"HTTP/2 stream {streamId} has no HEADERS yet; DATA cannot come first.");
        }

        var count = Math.Min(data.Length, Math.Min(ConnectionSendWindow.Available, sendingStream.SendWindow.Available));
        var isLastFrameEndStream = isEndStream && count == data.Length;
        if (count == 0 && !isLastFrameEndStream)
        {
            return 0;
        }

        // Taken from the windows before the write: a caller that gives up on the write may leave it to finish, and
        // what other streams send next must not overrun the connection's window (ADR-1824).
        _ = ConnectionSendWindow.TryConsume(count);
        _ = sendingStream.SendWindow.TryConsume(count);
        await WriteFramesAsync(CreateDataFrames(streamId, data[..count], isLastFrameEndStream), cancellationToken).ConfigureAwait(false);
        EndLocally(streamId, sendingStream, isLastFrameEndStream);
        return count;
    }

    /// <summary>
    /// Grows a stream's receive window beyond <see cref="ClientInitialWindowSize" /> with a
    /// WINDOW_UPDATE; the window is kept topped up to its new size from then on.
    /// </summary>
    /// <param name="streamId">An open stream.</param>
    /// <param name="increment">How many bytes to grow it by.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the WINDOW_UPDATE is written.</returns>
    /// <exception cref="InvalidOperationException">The stream is not open.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="increment" /> is not positive, or would grow the window past 2^31 - 1.</exception>
    public async Task IncreaseStreamReceiveWindowAsync(int streamId, int increment, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(increment);
        var openStream = GetOpenStream(streamId);
        if (openStream.ReceiveWindow.Size + increment > Http2FlowControlWindow.MaximumSize)
        {
            throw new ArgumentOutOfRangeException(nameof(increment), increment, "The increment would grow the window past 2^31 - 1.");
        }

        await WriteFrameAsync(Http2FrameFactory.CreateWindowUpdate(streamId, increment), cancellationToken).ConfigureAwait(false);
        _ = openStream.ReceiveWindow.TryAdjust(increment);
        openStream.ReceiveWindowTarget = openStream.ReceiveWindow.Size;
    }

    /// <summary>
    /// Ends a stream with RST_STREAM. Frames the peer still sends on it are ignored.
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="errorCode">Why, usually <see cref="Http2ErrorCode.Cancel" />.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the frame is written.</returns>
    /// <exception cref="InvalidOperationException">The stream was never opened: RST_STREAM on an idle stream is a protocol error.</exception>
    public async Task ResetStreamAsync(int streamId, Http2ErrorCode errorCode, CancellationToken cancellationToken)
    {
        if (IsIdle(streamId))
        {
            throw new InvalidOperationException($"HTTP/2 stream {streamId} was never opened.");
        }

        _ = streams.Remove(streamId);
        await WriteFrameAsync(Http2FrameFactory.CreateRstStream(streamId, errorCode), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends a PING, which the peer echoes with ACK.
    /// </summary>
    /// <param name="opaqueData">The eight opaque bytes, as a big-endian number.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the frame is written.</returns>
    public async Task SendPingAsync(ulong opaqueData, CancellationToken cancellationToken) =>
        await WriteFrameAsync(Http2FrameFactory.CreatePing(opaqueData, isAcknowledgement: false), cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Sends GOAWAY with no debug data. A client accepts no peer-initiated stream, so the last
    /// stream is 0.
    /// </summary>
    /// <param name="errorCode">Why the connection is closing.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the frame is written.</returns>
    public Task SendGoAwayAsync(Http2ErrorCode errorCode, CancellationToken cancellationToken) =>
        SendGoAwayAsync(errorCode, ReadOnlyMemory<byte>.Empty, cancellationToken);

    /// <summary>
    /// Sends GOAWAY carrying <paramref name="debugData" />, as curl closes a connection with
    /// <c>shutdown</c> (BL-817). A client accepts no peer-initiated stream, so the last stream
    /// is 0. Once written, <see cref="IsGoAwaySent" /> is set.
    /// </summary>
    /// <param name="errorCode">Why the connection is closing.</param>
    /// <param name="debugData">The opaque debug data the frame ends with.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the frame is written.</returns>
    public async Task SendGoAwayAsync(Http2ErrorCode errorCode, ReadOnlyMemory<byte> debugData, CancellationToken cancellationToken)
    {
        await WriteFrameAsync(Http2FrameFactory.CreateGoAway(0, errorCode, debugData), cancellationToken).ConfigureAwait(false);
        IsGoAwaySent = true;
    }

    /// <summary>
    /// Reads frames until one carries something for a stream: DATA, or a complete header
    /// block. Every other frame is handled on the way: SETTINGS applied and acknowledged,
    /// PING answered, WINDOW_UPDATE applied, PRIORITY and unknown types ignored. A header
    /// block is returned even for a stream this endpoint reset, because the HPACK decoder
    /// must see every block.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The stream frame, or <see langword="null" /> when the peer closed the connection between frames.</returns>
    /// <exception cref="Http2ProtocolException">The peer broke RFC 9113; GOAWAY has been sent with the error code.</exception>
    /// <exception cref="Http2StreamResetException">The peer reset a stream this endpoint has open.</exception>
    /// <exception cref="Http2GoAwayException">The peer sent GOAWAY leaving an open stream unprocessed (its last stream ID below the stream), whatever its error code: that stream is forgotten and, unless <see cref="Http2GoAwayException.EndsConnection" />, the next read goes on with the streams it still covers (STD-420, STD-522).</exception>
    /// <exception cref="EndOfStreamException">The peer closed the connection part way through a frame or header block.</exception>
    /// <exception cref="InvalidOperationException">The connection already failed with a protocol error.</exception>
    public async Task<Http2StreamFrame?> ReadStreamFrameAsync(CancellationToken cancellationToken)
    {
        Http2StreamFrame? streamFrame;
        do
        {
            streamFrame = await ReadFrameAsync(cancellationToken).ConfigureAwait(false);
        }
        while (streamFrame is null && !IsClosedByPeer);

        return streamFrame;
    }

    /// <summary>
    /// Reads and handles exactly one frame, as <see cref="ReadStreamFrameAsync" /> handles each:
    /// the way to take in the peer's WINDOW_UPDATE while DATA waits for window, since the peer
    /// may send nothing for a stream until the body is whole.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// The stream frame the frame completed - DATA, or the end of a header block - or
    /// <see langword="null" /> when it completed none or the peer closed the connection
    /// between frames, which <see cref="IsClosedByPeer" /> then tells.
    /// </returns>
    /// <exception cref="Http2ProtocolException">The peer broke RFC 9113; GOAWAY has been sent with the error code.</exception>
    /// <exception cref="Http2StreamResetException">The peer reset a stream this endpoint has open.</exception>
    /// <exception cref="Http2GoAwayException">The peer sent GOAWAY leaving an open stream unprocessed (its last stream ID below the stream), whatever its error code: that stream is forgotten and, unless <see cref="Http2GoAwayException.EndsConnection" />, the next read goes on with the streams it still covers (STD-420, STD-522).</exception>
    /// <exception cref="EndOfStreamException">The peer closed the connection part way through a frame or header block.</exception>
    /// <exception cref="InvalidOperationException">The connection already failed with a protocol error.</exception>
    public async Task<Http2StreamFrame?> ReadFrameAsync(CancellationToken cancellationToken)
    {
        ThrowIfFailed();
        try
        {
            return await ReadOneFrameAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Http2ProtocolException exception)
        {
            connectionError = exception;
        }

        await SendGoAwayAfterErrorAsync(connectionError, cancellationToken).ConfigureAwait(false);
        throw connectionError;
    }

    private async Task SendGoAwayAfterErrorAsync(Http2ProtocolException error, CancellationToken cancellationToken)
    {
        try
        {
            await SendGoAwayAsync(error.ErrorCode, error.GoAwayDebugData, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The transport is already gone; the protocol error is still what the caller hears.
        }
    }

    private List<Http2Frame> CreateDataFrames(int streamId, ReadOnlyMemory<byte> data, bool isEndStream)
    {
        List<Http2Frame> frames = [];
        var offset = 0;
        do
        {
            var size = Math.Min(data.Length - offset, PeerSettings.MaxFrameSize);
            var chunk = data.Slice(offset, size);
            offset += size;
            frames.Add(Http2FrameFactory.CreateData(streamId, chunk, isEndStream && offset == data.Length));
        }
        while (offset < data.Length);

        return frames;
    }

    /// <summary>Writes <paramref name="frames" /> in one write, then reports each to <see cref="FrameObserver" />.</summary>
    private async Task WriteFramesAsync(List<Http2Frame> frames, CancellationToken cancellationToken)
    {
        var buffer = new ArrayBufferWriter<byte>();
        foreach (var frame in frames)
        {
            buffer.Write(Http2FrameCodec.Serialize(frame));
        }

        await stream.WriteAsync(buffer.WrittenMemory, cancellationToken).ConfigureAwait(false);
        ReportSent(frames);
    }

    private void ReportSent(IEnumerable<Http2Frame> frames)
    {
        if (FrameObserver is { } observer)
        {
            foreach (var frame in frames)
            {
                observer.FrameSent(frame);
            }
        }
    }

    private void ThrowIfFailed()
    {
        if (connectionError is not null)
        {
            throw new InvalidOperationException("The HTTP/2 connection failed with a protocol error; a new connection is needed.", connectionError);
        }
    }

    private void EndLocally(int streamId, Http2Stream sendingStream, bool isEndStream)
    {
        sendingStream.IsLocalEnded = isEndStream;
        ForgetIfClosed(streamId, sendingStream);
    }

    private void ForgetIfClosed(int streamId, Http2Stream closingStream)
    {
        if (closingStream.IsClosed)
        {
            _ = streams.Remove(streamId);
        }
    }

    private static Http2ProtocolException ProtocolError(string detail) => new(Http2ErrorCode.ProtocolError, detail);

    private static Http2ProtocolException FlowControlError(string detail) => new(Http2ErrorCode.FlowControlError, detail);

    private Http2StreamFrame? EndOfConnection() => pendingHeaderBlock is null
        ? null
        : throw new EndOfStreamException($"The connection closed part way through stream {pendingHeaderBlock.StreamId}'s header block.");

    private async Task<Http2StreamFrame?> ReadOneFrameAsync(CancellationToken cancellationToken)
    {
        Http2Frame? frame;
        try
        {
            frame = await Http2FrameCodec.ReadAsync(stream, Http2FrameCodec.DefaultMaximumFrameSize, cancellationToken).ConfigureAwait(false);
        }
        catch (Http2TruncatedFrameException cut) when (IsDataOfOpenStream(cut))
        {
            // The bytes that arrived are handed on; the next read finds the connection closed (STD-569).
            return new Http2StreamFrame(Http2FrameType.Data, cut.Frame.StreamId, cut.DataReceived, IsEndStream: false);
        }

        if (frame is null)
        {
            IsClosedByPeer = true;
            return EndOfConnection();
        }

        FrameObserver?.FrameReceived(frame);
        CountAcknowledgementsOwed(frame);
        return await ReceiveFrameAsync(frame, cancellationToken).ConfigureAwait(false);
    }

    private bool IsDataOfOpenStream(Http2TruncatedFrameException cut) =>
        ReturnsDataOfACutFrame && cut.Frame.Type == Http2FrameType.Data && pendingHeaderBlock is null && streams.ContainsKey(cut.Frame.StreamId) && !cut.DataReceived.IsEmpty;

    private void CountAcknowledgementsOwed(Http2Frame frame)
    {
        if (frame.Type is not (Http2FrameType.Ping or Http2FrameType.Settings) || frame.HasFlag(Http2FrameFlags.Acknowledgement))
        {
            acknowledgementsOwed = 0;
            return;
        }

        if (++acknowledgementsOwed > MaximumAcknowledgementsOwed)
        {
            throw new Http2ProtocolException(Http2ErrorCode.EnhanceYourCalm, $"the peer sent more than {MaximumAcknowledgementsOwed} PING or SETTINGS frames in a row")
            {
                ReceiveError = Http2ReceiveError.Flooded,
            };
        }
    }

    private Task<Http2StreamFrame?> ReceiveFrameAsync(Http2Frame frame, CancellationToken cancellationToken)
    {
        if (pendingHeaderBlock is not null)
        {
            return Task.FromResult(ContinueHeaderBlock(pendingHeaderBlock, frame));
        }

        if (frame.Type == Http2FrameType.Data)
        {
            return ReceiveDataAsync(frame, cancellationToken);
        }

        if (frame.Type == Http2FrameType.Headers)
        {
            return Task.FromResult(ReceiveHeaders(frame));
        }

        if (frame.Type == Http2FrameType.Continuation)
        {
            throw ProtocolError($"CONTINUATION on stream {frame.StreamId} with no header block open");
        }

        if (frame.Type == Http2FrameType.PushPromise)
        {
            return Task.FromResult(ReceivePushPromise(frame));
        }

        return ReceiveConnectionFrameAsync(frame, cancellationToken);
    }

    /// <summary>
    /// Takes a PUSH_PROMISE (RFC 9113 sections 6.6 and 8.4): with push on, it must come on a
    /// stream this client opened and promise an even stream above every earlier promise. The
    /// promised stream is reserved half closed by this endpoint, so its HEADERS and DATA arrive
    /// like any stream's; the caller resets it if it does not want the push. With push off it
    /// is a PROTOCOL_ERROR whose GOAWAY says <c>PUSH_PROMISE: push disabled</c>, as nghttp2's
    /// does (measured with curl 8.22.0, BL-3912 Notes).
    /// </summary>
    private Http2StreamFrame? ReceivePushPromise(Http2Frame frame)
    {
        if (!IsPushEnabled)
        {
            throw new Http2ProtocolException(Http2ErrorCode.ProtocolError, $"PUSH_PROMISE on stream {frame.StreamId} though SETTINGS_ENABLE_PUSH is 0")
            {
                GoAwayDebugData = PushDisabledDebugData,
                InvalidFrame = frame,
            };
        }

        var payload = Http2FramePayloadParser.ParsePushPromise(frame);
        RequirePushParent(frame.StreamId);
        ReservePromisedStream(frame.StreamId, payload.PromisedStreamId);
        if (frame.HasFlag(Http2FrameFlags.EndHeaders))
        {
            return CompletePushPromise(frame.StreamId, payload.PromisedStreamId, payload.Fragment);
        }

        pendingHeaderBlock = new PendingHeaderBlock(frame.StreamId, null, false, payload.PromisedStreamId);
        pendingHeaderBlock.Fragments.Write(payload.Fragment.Span);
        return null;
    }

    private void RequirePushParent(int parentStreamId)
    {
        if (parentStreamId % 2 == 0)
        {
            throw ProtocolError($"PUSH_PROMISE on stream {parentStreamId}, which the client did not open");
        }

        _ = FindReceivingStream(parentStreamId);
    }

    private void ReservePromisedStream(int parentStreamId, int promisedStreamId)
    {
        if (promisedStreamId % 2 != 0 || promisedStreamId <= highestPromisedStreamId)
        {
            throw ProtocolError($"PUSH_PROMISE on stream {parentStreamId} promised stream {promisedStreamId}, not an even stream above {highestPromisedStreamId}");
        }

        highestPromisedStreamId = promisedStreamId;
        streams[promisedStreamId] = new Http2Stream(PeerSettings.InitialWindowSize, streamReceiveWindowSize)
        {
            IsHeadersSent = true,
            IsLocalEnded = true,
        };
    }

    private static Http2StreamFrame CompletePushPromise(int parentStreamId, int promisedStreamId, ReadOnlyMemory<byte> headerBlock) =>
        new(Http2FrameType.PushPromise, parentStreamId, headerBlock, IsEndStream: false) { PromisedStreamId = promisedStreamId };

    private async Task<Http2StreamFrame?> ReceiveConnectionFrameAsync(Http2Frame frame, CancellationToken cancellationToken)
    {
        switch (frame.Type)
        {
            case Http2FrameType.Priority:
                _ = Http2FramePayloadParser.ParsePriority(frame);
                break;
            case Http2FrameType.RstStream:
                ReceiveRstStream(frame);
                break;
            case Http2FrameType.Settings:
                await ReceiveSettingsAsync(frame, cancellationToken).ConfigureAwait(false);
                break;
            case Http2FrameType.Ping:
                await ReceivePingAsync(frame, cancellationToken).ConfigureAwait(false);
                break;
            case Http2FrameType.GoAway:
                ReceiveGoAway(frame);
                break;
            case Http2FrameType.WindowUpdate:
                ReceiveWindowUpdate(frame);
                break;
        }

        return null;
    }

    private async Task<Http2StreamFrame?> ReceiveDataAsync(Http2Frame frame, CancellationToken cancellationToken)
    {
        var data = Http2FramePayloadParser.ParseData(frame);
        var receivingStream = FindReceivingStream(frame.StreamId);
        if (!ConnectionReceiveWindow.TryConsume(frame.Payload.Length))
        {
            throw FlowControlError($"DATA of {frame.Payload.Length} bytes overran the connection's receive window of {ConnectionReceiveWindow.Size}");
        }

        await TopUpReceiveWindowAsync(0, ConnectionReceiveWindow, connectionReceiveWindowTarget, cancellationToken).ConfigureAwait(false);
        if (receivingStream is null)
        {
            return null;
        }

        if (!receivingStream.ReceiveWindow.TryConsume(frame.Payload.Length))
        {
            throw FlowControlError($"DATA of {frame.Payload.Length} bytes overran stream {frame.StreamId}'s receive window of {receivingStream.ReceiveWindow.Size}");
        }

        var isEndStream = frame.HasFlag(Http2FrameFlags.EndStream);
        if (!isEndStream)
        {
            await TopUpReceiveWindowAsync(frame.StreamId, receivingStream.ReceiveWindow, receivingStream.ReceiveWindowTarget, cancellationToken).ConfigureAwait(false);
        }

        EndRemotely(frame.StreamId, receivingStream, isEndStream);
        return new Http2StreamFrame(Http2FrameType.Data, frame.StreamId, data, isEndStream);
    }

    private async Task TopUpReceiveWindowAsync(int streamId, Http2FlowControlWindow window, long targetSize, CancellationToken cancellationToken)
    {
        var increment = targetSize - window.Size;
        if (increment < targetSize / 2)
        {
            return;
        }

        _ = window.TryAdjust(increment);
        await WriteFrameAsync(Http2FrameFactory.CreateWindowUpdate(streamId, (int)increment), cancellationToken).ConfigureAwait(false);
    }

    private Http2StreamFrame? ReceiveHeaders(Http2Frame frame)
    {
        var payload = Http2FramePayloadParser.ParseHeaders(frame);
        var receivingStream = FindReceivingStream(frame.StreamId);
        var isEndStream = frame.HasFlag(Http2FrameFlags.EndStream);
        if (frame.HasFlag(Http2FrameFlags.EndHeaders))
        {
            return CompleteHeaderBlock(frame.StreamId, receivingStream, payload.Fragment, isEndStream);
        }

        pendingHeaderBlock = new PendingHeaderBlock(frame.StreamId, receivingStream, isEndStream);
        pendingHeaderBlock.Fragments.Write(payload.Fragment.Span);
        return null;
    }

    private Http2StreamFrame? ContinueHeaderBlock(PendingHeaderBlock pending, Http2Frame frame)
    {
        if (frame.Type != Http2FrameType.Continuation || frame.StreamId != pending.StreamId)
        {
            throw new Http2ProtocolException(Http2ErrorCode.ProtocolError, $"{frame.Type} on stream {frame.StreamId} interrupted stream {pending.StreamId}'s header block")
            {
                UnfinishedHeaderBlock = pending.Fragments.WrittenMemory.ToArray(),
                UnfinishedHeaderBlockStreamId = pending.StreamId,
            };
        }

        if (++pending.ContinuationFrameCount > MaximumContinuationFrames)
        {
            throw new Http2ProtocolException(Http2ErrorCode.EnhanceYourCalm, $"stream {pending.StreamId}'s header block takes more than {MaximumContinuationFrames} CONTINUATION frames")
            {
                ReceiveError = Http2ReceiveError.TooManyContinuations,
                UnfinishedHeaderBlock = pending.Fragments.WrittenMemory.ToArray(),
                UnfinishedHeaderBlockStreamId = pending.StreamId,
            };
        }

        pending.Fragments.Write(frame.Payload.Span);
        if (!frame.HasFlag(Http2FrameFlags.EndHeaders))
        {
            return null;
        }

        pendingHeaderBlock = null;
        return pending.PromisedStreamId == 0
            ? CompleteHeaderBlock(pending.StreamId, pending.Stream, pending.Fragments.WrittenMemory, pending.IsEndStream)
            : CompletePushPromise(pending.StreamId, pending.PromisedStreamId, pending.Fragments.WrittenMemory);
    }

    private Http2StreamFrame CompleteHeaderBlock(int streamId, Http2Stream? receivingStream, ReadOnlyMemory<byte> headerBlock, bool isEndStream)
    {
        if (receivingStream is not null)
        {
            EndRemotely(streamId, receivingStream, isEndStream);
        }

        return new Http2StreamFrame(Http2FrameType.Headers, streamId, headerBlock, isEndStream);
    }

    private void EndRemotely(int streamId, Http2Stream receivingStream, bool isEndStream)
    {
        receivingStream.IsRemoteEnded = isEndStream;
        ForgetIfClosed(streamId, receivingStream);
    }

    /// <summary>
    /// A RST_STREAM with NO_ERROR after the whole response arrived is the server declining
    /// the rest of the request body (RFC 9113 section 8.1): the response stands.
    /// </summary>
    private void ReceiveRstStream(Http2Frame frame)
    {
        var errorCode = Http2FramePayloadParser.ParseRstStream(frame);
        if (streams.Remove(frame.StreamId, out var resetStream))
        {
            streamsResetByPeer[frame.StreamId] = errorCode;
            if (errorCode == Http2ErrorCode.NoError && resetStream.IsRemoteEnded)
            {
                return;
            }

            throw new Http2StreamResetException(frame.StreamId, errorCode);
        }

        if (IsIdle(frame.StreamId))
        {
            throw ProtocolError($"RST_STREAM on stream {frame.StreamId}, which was never opened");
        }
    }

    private async Task ReceiveSettingsAsync(Http2Frame frame, CancellationToken cancellationToken)
    {
        var settings = Http2FramePayloadParser.ParseSettings(frame);
        if (frame.HasFlag(Http2FrameFlags.Acknowledgement))
        {
            // An acknowledgement with no SETTINGS left to acknowledge is refused (STD-569).
            if (settingsAwaitingAcknowledgement == 0)
            {
                throw ProtocolError("SETTINGS acknowledgement with no SETTINGS outstanding");
            }

            settingsAwaitingAcknowledgement--;
            IsClientSettingsAcknowledged = true;
            return;
        }

        if (settings.Count > MaximumSettingsEntries)
        {
            throw new Http2ProtocolException(Http2ErrorCode.EnhanceYourCalm, $"SETTINGS: too many setting entries ({settings.Count}, more than {MaximumSettingsEntries})");
        }

        foreach (var setting in settings)
        {
            ApplyPeerSetting(setting);
        }

        IsPeerSettingsReceived = true;
        await WriteFrameAsync(Http2FrameFactory.CreateSettingsAcknowledgement(), cancellationToken).ConfigureAwait(false);
    }

    private void ApplyPeerSetting(Http2Setting setting)
    {
        if (setting is { Identifier: Http2SettingIdentifier.EnablePush, Value: 1 })
        {
            throw ProtocolError("a server sent SETTINGS_ENABLE_PUSH of 1");
        }

        if (setting.Identifier == EnableConnectProtocol)
        {
            ApplyEnableConnectProtocol(setting.Value);
        }

        var previousInitialWindowSize = PeerSettings.InitialWindowSize;
        PeerSettings.Apply(setting);
        var delta = (long)PeerSettings.InitialWindowSize - previousInitialWindowSize;
        foreach (var (streamId, openStream) in streams)
        {
            if (!openStream.SendWindow.TryAdjust(delta))
            {
                throw FlowControlError($"SETTINGS_INITIAL_WINDOW_SIZE grew stream {streamId}'s window past 2^31 - 1");
            }
        }
    }

    /// <summary>Takes SETTINGS_ENABLE_CONNECT_PROTOCOL (RFC 8441 section 3): 0 or 1, and never 0 once it was 1.</summary>
    private void ApplyEnableConnectProtocol(uint value)
    {
        if (value > 1 || (value == 0 && isConnectProtocolEnabled))
        {
            throw ProtocolError($"SETTINGS_ENABLE_CONNECT_PROTOCOL of {value}");
        }

        isConnectProtocolEnabled = value == 1;
    }

    private async Task ReceivePingAsync(Http2Frame frame, CancellationToken cancellationToken)
    {
        var opaqueData = Http2FramePayloadParser.ParsePing(frame);
        if (!frame.HasFlag(Http2FrameFlags.Acknowledgement))
        {
            await WriteFrameAsync(Http2FrameFactory.CreatePing(opaqueData, isAcknowledgement: true), cancellationToken).ConfigureAwait(false);
        }
    }

    private void ReceiveGoAway(Http2Frame frame)
    {
        var goAway = Http2FramePayloadParser.ParseGoAway(frame);
        if (goAway.LastStreamId > PeerGoAway?.LastStreamId)
        {
            throw ProtocolError($"GOAWAY raised the last stream to {goAway.LastStreamId} from {PeerGoAway.LastStreamId}");
        }

        PeerGoAway = goAway;
        var isAnyLeftUnprocessed = ForgetUnprocessedStreams(goAway.LastStreamId);
        var endsConnection = EndsConnection(goAway);
        if (isAnyLeftUnprocessed || endsConnection)
        {
            throw new Http2GoAwayException(goAway, endsConnection);
        }
    }

    /// <summary>
    /// Forgets every stream this client opened above <paramref name="lastStreamId" />, which the peer will not process, as
    /// nghttp2 closes each of them on a GOAWAY and leaves the others open (STD-522); one whose response has already ended
    /// has nothing left to lose and stays.
    /// </summary>
    /// <returns>Whether there was any.</returns>
    private bool ForgetUnprocessedStreams(int lastStreamId)
    {
        int[] unprocessed = [.. streams.Where(open => IsAboveLastStream(open.Key, lastStreamId) && !open.Value.IsRemoteEnded).Select(open => open.Key)];
        foreach (var streamId in unprocessed)
        {
            _ = streams.Remove(streamId);
        }

        return unprocessed.Length > 0;
    }

    private static bool IsAboveLastStream(int streamId, int lastStreamId) => streamId % 2 == 1 && streamId > lastStreamId;

    /// <summary>
    /// A GOAWAY ends the connection when it carries an error and no stream is left open; the streams it covers run to
    /// their end, their head included (STD-420, STD-536).
    /// </summary>
    private bool EndsConnection(Http2GoAwayPayload goAway) =>
        goAway.ErrorCode != Http2ErrorCode.NoError && streams.Count == 0;

    private void ReceiveWindowUpdate(Http2Frame frame)
    {
        var increment = Http2FramePayloadParser.ParseWindowUpdate(frame);
        var window = frame.StreamId == 0 ? ConnectionSendWindow : FindSendWindow(frame.StreamId);
        if (window is not null && !window.TryAdjust(increment))
        {
            throw new Http2ProtocolException(Http2ErrorCode.FlowControlError, $"WINDOW_UPDATE grew stream {frame.StreamId}'s window past 2^31 - 1")
            {
                InvalidFrame = frame.StreamId == 0 ? null : frame,
            };
        }
    }

    private Http2FlowControlWindow? FindSendWindow(int streamId)
    {
        if (streams.TryGetValue(streamId, out var openStream))
        {
            return openStream.SendWindow;
        }

        return IsIdle(streamId) ? throw ProtocolError($"WINDOW_UPDATE on stream {streamId}, which was never opened") : null;
    }

    private Http2Stream? FindReceivingStream(int streamId)
    {
        if (streams.TryGetValue(streamId, out var openStream))
        {
            return openStream.IsRemoteEnded
                ? throw new Http2ProtocolException(Http2ErrorCode.StreamClosed, $"a frame on stream {streamId} after its END_STREAM")
                : openStream;
        }

        return IsIdle(streamId) ? throw ProtocolError($"a frame on stream {streamId}, which was never opened") : null;
    }

    /// <summary>
    /// Whether a stream is still idle: an odd one this client has not opened, or an even one
    /// (or 0) no PUSH_PROMISE has reserved.
    /// </summary>
    private bool IsIdle(int streamId) => streamId % 2 == 0
        ? streamId == 0 || streamId > highestPromisedStreamId
        : streamId >= nextStreamId;

    /// <summary>
    /// Gives an open stream; fails with the peer's GOAWAY for one it left unprocessed, which a caller that did not read the
    /// GOAWAY itself still writes to (STD-522), and with its RST_STREAM for one it reset, which a write can follow
    /// before the stream's owner has seen it (BL-7065).
    /// </summary>
    private Http2Stream GetOpenStream(int streamId)
    {
        ThrowIfFailed();
        if (streams.TryGetValue(streamId, out var openStream))
        {
            return openStream;
        }

        if (streamsResetByPeer.TryGetValue(streamId, out var resetCode))
        {
            throw new Http2StreamResetException(streamId, resetCode);
        }

        throw PeerGoAway is { } goAway && IsAboveLastStream(streamId, goAway.LastStreamId)
            ? new Http2GoAwayException(goAway, EndsConnection(goAway))
            : new InvalidOperationException($"HTTP/2 stream {streamId} is not open.");
    }

    private Http2Stream GetSendingStream(int streamId)
    {
        var openStream = GetOpenStream(streamId);
        return openStream.IsLocalEnded
            ? throw new InvalidOperationException($"HTTP/2 stream {streamId} has already been ended by this endpoint.")
            : openStream;
    }

    private async Task WriteFrameAsync(Http2Frame frame, CancellationToken cancellationToken)
    {
        await Http2FrameCodec.WriteAsync(stream, frame, cancellationToken).ConfigureAwait(false);
        FrameObserver?.FrameSent(frame);
    }

    /// <summary>
    /// A header block whose HEADERS or PUSH_PROMISE frame has arrived and whose CONTINUATION
    /// frames are still coming; <c>PromisedStreamId</c> is 0 for HEADERS.
    /// </summary>
    private sealed record PendingHeaderBlock(int StreamId, Http2Stream? Stream, bool IsEndStream, int PromisedStreamId = 0)
    {
        public ArrayBufferWriter<byte> Fragments { get; } = new();

        public int ContinuationFrameCount { get; set; }
    }
}
