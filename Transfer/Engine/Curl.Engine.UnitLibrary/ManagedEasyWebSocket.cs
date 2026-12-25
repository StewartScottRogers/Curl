using Curl.Api.Codes;
using Curl.Api.EngineContracts.WebSocket;
using Curl.Api.Options.Protocols;
using Curl.Original.Protocol.Ws;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// libcurl's WebSocket API over the connection a <see cref="ManagedEasyTransfer" /> perform with
/// <c>CURLOPT_CONNECT_ONLY</c> 2 upgraded and left open (ADR-0616). A receive decodes the server's frames with
/// <see cref="WsFrameMetadataDecoder" /> and hands their payload over a run at a time, as much as the buffer holds,
/// with the frame's <c>CURLWS_*</c> bits, offset and bytes left; it never waits: it starts one read and answers
/// <see cref="CurlCode.Again" /> while that read runs or while only part of a frame has come. Unless
/// <paramref name="options" /> holds <c>CURLWS_NOAUTOPONG</c> or <c>CURLWS_RAW_MODE</c>, each ping received is answered
/// with a pong carrying its payload and is not handed over; the pong waits behind a frame partly sent. A send encodes
/// one masked frame from the bits given (<see cref="WebSocketFrameFlags.TryFrameOf" />), or under
/// <c>CURLWS_RAW_MODE</c> takes the bytes as they are, which <c>lib/ws.c</c> allows only with no bits and no fragment
/// size (BL-2444), and writes what the connection takes without waiting (<see cref="ManagedEasyWebSocketSender" />,
/// BL-6867). A frame may also be sent in parts, its head
/// announcing the whole payload, under <c>CURLWS_OFFSET</c> or after <see cref="StartFrameAsync" /> (BL-2481); a receive decodes frames either way, as
/// <c>curl_ws_recv</c> does. With options no longer connect-only both answer
/// <see cref="CurlCode.UnsupportedProtocol" />, and with no upgraded connection <see cref="CurlCode.BadFunctionArgument" />.
/// </summary>
/// <param name="isConnectOnly">Whether the handle's options set <c>CURLOPT_CONNECT_ONLY</c> now.</param>
/// <param name="options">The handle's <c>CURLOPT_WS_OPTIONS</c> bits now.</param>
/// <param name="randomSource">Supplies each sent frame's mask.</param>
internal sealed class ManagedEasyWebSocket(Func<bool> isConnectOnly, Func<WebSocketOptionBits> options, IWebSocketRandomSource randomSource) : IEasyWebSocket
{
    /// <summary>The bits either of which leaves a received ping unanswered, as <c>lib/ws.c</c> sends no pong under them.</summary>
    private const WebSocketOptionBits SilencesPongs = WebSocketOptionBits.NoAutoPong | WebSocketOptionBits.RawMode;

    /// <summary>How many bytes one read asks the connection for.</summary>
    internal const int ReadSize = 16 * 1024;

    private readonly Queue<WsFrameRun> runs = new();

    private IConnection? connection;

    private WsFrameMetadataDecoder decoder = new();

    private int deliveredOfRun;

    private CurlWebSocketFlags messageType;

    private ManagedEasyWebSocketSender sender = new(randomSource);

    private CurlCode? streamFailure;

    private Task<int>? pendingRead;

    private byte[] readBuffer = [];

    private CurlWebSocketFrame? receivedFrame;

    /// <summary>
    /// <c>curl_ws_meta</c>, as libcurl's <c>ws->recvframe</c>: with options not connect-only, the frame of the payload
    /// a perform last handed to the write callback (<see cref="PerformConnection" />'s <c>Frame</c>, upstream test2302,
    /// BL-2711); otherwise the frame of the data the last receive handed over, or <see langword="null" /> before any
    /// since the connection was upgraded.
    /// </summary>
    public CurlWebSocketFrame? CurrentFrame =>
        !isConnectOnly() && PerformConnection.Frame is { } written ? PerformFrameOf(written, PerformConnection.MessageOpcode) : receivedFrame;

    /// <summary>
    /// Gets the frames a read-callback upload of a perform that is not connect-only goes out in, which
    /// <see cref="StartFrameAsync" /> starts frames in while the upload is sent (BL-2611, ADR-0669).
    /// </summary>
    internal WsUploadFrames UploadFrames { get; } = new();

    /// <summary>
    /// Gets the connection a perform that is not connect-only exchanges frames on while it does, which a send from
    /// the write callback writes to (BL-2710).
    /// </summary>
    internal WsPerformConnection PerformConnection { get; } = new();

    /// <summary>
    /// Closes the connection open now, if any, keeps <paramref name="upgraded" /> in its place and decodes
    /// <paramref name="alreadyReceived" />, the bytes that came with the <c>101</c>, answering a ping among them; a pong
    /// that cannot be written fails the stream with <see cref="CurlCode.SendError" />.
    /// </summary>
    /// <param name="upgraded">The connection the upgrade left open.</param>
    /// <param name="alreadyReceived">The bytes received after the reply head.</param>
    /// <returns>A task that completes once the earlier connection is closed and the bytes are decoded.</returns>
    internal async ValueTask OpenAsync(IConnection upgraded, ReadOnlyMemory<byte> alreadyReceived)
    {
        await CloseAsync().ConfigureAwait(false);
        connection = upgraded;
        Decode(alreadyReceived);
        if (await sender.FlushControlFramesAsync(upgraded).ConfigureAwait(false) == CurlCode.SendError)
        {
            streamFailure ??= CurlCode.SendError;
        }
    }

    /// <summary>Closes the connection open now, if any, forgetting every frame not yet handed over.</summary>
    /// <returns>A task that completes once the connection is closed.</returns>
    internal async ValueTask CloseAsync()
    {
        IConnection? open = connection;
        connection = null;
        decoder = new WsFrameMetadataDecoder();
        runs.Clear();
        deliveredOfRun = 0;
        messageType = CurlWebSocketFlags.None;
        sender = new ManagedEasyWebSocketSender(randomSource);
        streamFailure = null;
        pendingRead = null;
        receivedFrame = null;
        if (open is not null)
        {
            await open.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Once it has handed a frame over or found nothing to hand over, a pong owed is written as far as the connection
    /// takes it, unless a frame being sent has payload left; when nothing was handed over and that write fails, the
    /// receive answers <see cref="CurlCode.SendError" />, as <c>curl_ws_recv</c>'s closing flush does (BL-6867).
    /// </remarks>
    public async ValueTask<CurlWebSocketReceiveResult> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CurlCode usable = UsableConnection(out IConnection? live);
        if (usable != CurlCode.Ok)
        {
            return new CurlWebSocketReceiveResult(usable, 0, default);
        }

        CurlCode read = runs.Count == 0 ? await ReadMoreAsync(live!).ConfigureAwait(false) : CurlCode.Ok;
        CurlWebSocketReceiveResult received = read == CurlCode.Ok
            ? await DeliverWholeFrameAsync(live!, buffer).ConfigureAwait(false)
            : new CurlWebSocketReceiveResult(read, 0, default);
        return await FlushPongAfterReceiveAsync(live!, received).ConfigureAwait(false);
    }

    /// <summary>
    /// <c>curl_ws_recv</c>'s closing flush: after a receive that handed a frame over or answered
    /// <see cref="CurlCode.Again" />, writes a pong owed; a failed write turns <see cref="CurlCode.Again" /> into
    /// <see cref="CurlCode.SendError" />.
    /// </summary>
    /// <param name="live">The upgraded connection.</param>
    /// <param name="received">The receive's result so far.</param>
    /// <returns>The receive's result.</returns>
    private async ValueTask<CurlWebSocketReceiveResult> FlushPongAfterReceiveAsync(IConnection live, CurlWebSocketReceiveResult received)
    {
        if (received.Result is not (CurlCode.Ok or CurlCode.Again))
        {
            return received;
        }

        CurlCode flushed = await sender.FlushControlFramesAsync(live).ConfigureAwait(false);
        return received.Result == CurlCode.Again && flushed == CurlCode.SendError ? received with { Result = CurlCode.SendError } : received;
    }

    /// <inheritdoc />
    public async ValueTask WaitForDataAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (runs.Count > 0 || streamFailure is not null || UsableConnection(out IConnection? live) != CurlCode.Ok)
        {
            return;
        }

        pendingRead ??= StartRead(live!);
        try
        {
            await pendingRead.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // A failed read ends the wait and a cancellation ends it too; the check below throws for the latter and the next receive answers RecvError for the former.
        }
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>
    /// Hands over the first waiting run as <see cref="Deliver" /> does, then keeps handing over the runs that continue
    /// its frame, as many as are already received and <paramref name="buffer" /> holds, so a buffer that holds a
    /// whole frame gets it in one call as libcurl's <c>curl_ws_recv</c> gives it (CGR-253).
    /// </summary>
    /// <param name="live">The upgraded connection.</param>
    /// <param name="buffer">Where the bytes go.</param>
    /// <returns>The receive's result, its frame spanning every run handed over.</returns>
    private async ValueTask<CurlWebSocketReceiveResult> DeliverWholeFrameAsync(IConnection live, Memory<byte> buffer)
    {
        CurlWebSocketReceiveResult first = Deliver(buffer.Span);
        int total = first.BytesReceived;
        long bytesLeft = first.Frame.BytesLeft;
        while (bytesLeft > 0 && total < buffer.Length && await ContinuesFrameAsync(live).ConfigureAwait(false))
        {
            CurlWebSocketReceiveResult next = Deliver(buffer.Span[total..]);
            total += next.BytesReceived;
            bytesLeft = next.Frame.BytesLeft;
        }

        CurlWebSocketFrame frame = first.Frame with { BytesLeft = bytesLeft, Length = total };
        receivedFrame = frame;
        return new CurlWebSocketReceiveResult(CurlCode.Ok, total, frame);
    }

    /// <summary>Whether a run of the current frame is waiting, taking a read that has already completed to find out.</summary>
    /// <param name="live">The upgraded connection.</param>
    /// <returns><see langword="true" /> when a run is waiting.</returns>
    private async ValueTask<bool> ContinuesFrameAsync(IConnection live) =>
        runs.Count > 0 || await ReadMoreAsync(live).ConfigureAwait(false) == CurlCode.Ok;

    /// <inheritdoc />
    /// <remarks>
    /// Under <c>CURLWS_OFFSET</c> the first call's <paramref name="fragmentSize" /> is the whole payload's size and the
    /// head announces it; while that frame has payload left, every call continues it whatever its bits, as
    /// <c>lib/ws.c</c> does (BL-2481, ADR-0665).
    /// </remarks>
    public async ValueTask<CurlWebSocketSendResult> SendAsync(ReadOnlyMemory<byte> buffer, long fragmentSize, CurlWebSocketFlags flags, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CurlCode usable = SendableConnection(out IConnection? live);
        if (usable != CurlCode.Ok)
        {
            return new CurlWebSocketSendResult(usable, 0);
        }

        bool waits = !isConnectOnly();
        return (options() & WebSocketOptionBits.RawMode) != 0
            ? await sender.SendRawAsync(live!, waits, buffer, fragmentSize, flags).ConfigureAwait(false)
            : await sender.SendFrameAsync(live!, waits, buffer, fragmentSize, flags).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// <c>curl_ws_start_frame</c> as <c>lib/ws.c</c>: under <c>CURLWS_RAW_MODE</c> <see cref="CurlCode.FailedInit" />;
    /// with no upgraded connection, a frame still unfinished or a negative length <see cref="CurlCode.SendError" />;
    /// bits naming no frame <see cref="CurlCode.BadFunctionArgument" />; otherwise it writes the frame's head announcing
    /// <paramref name="frameLength" /> bytes, which the following sends supply (ADR-0665). On a perform that is not
    /// connect-only the head goes to <see cref="UploadFrames" /> instead, so a read callback that calls it starts the
    /// frame its bytes fill; outside an upload being sent it answers <see cref="CurlCode.SendError" /> (BL-2611, ADR-0669).
    /// </remarks>
    public async ValueTask<CurlCode> StartFrameAsync(CurlWebSocketFlags flags, long frameLength, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if ((options() & WebSocketOptionBits.RawMode) != 0)
        {
            return CurlCode.FailedInit;
        }

        if (!isConnectOnly())
        {
            return StartUploadFrame(flags, frameLength);
        }

        if (UsableConnection(out IConnection? live) != CurlCode.Ok)
        {
            return CurlCode.SendError;
        }

        return await sender.StartFrameAsync(live!, flags, frameLength).ConfigureAwait(false);
    }

    /// <summary>
    /// Starts a frame of the upload a perform that is not connect-only is sending, as <c>curl_ws_start_frame</c> writes
    /// its head to <c>ws->sendbuf</c> for <c>cr_ws_read</c>: <see cref="CurlCode.SendError" /> for a negative length,
    /// no upload being sent or a frame unfinished, <see cref="CurlCode.BadFunctionArgument" /> for bits naming no frame.
    /// </summary>
    /// <param name="flags">The frame's bits.</param>
    /// <param name="frameLength">The frame's whole payload size.</param>
    /// <returns>Whether the frame started.</returns>
    private CurlCode StartUploadFrame(CurlWebSocketFlags flags, long frameLength)
    {
        if (frameLength < 0 || !UploadFrames.CanStartFrame)
        {
            return CurlCode.SendError;
        }

        if (!WebSocketFrameFlags.TryFrameOf(flags & ~CurlWebSocketFlags.Offset, UploadFrames.ContinuesMessage, out WsOpcode opcode, out bool isFinal))
        {
            return CurlCode.BadFunctionArgument;
        }

        UploadFrames.StartFrame(opcode, isFinal, frameLength, randomSource);
        return CurlCode.Ok;
    }

    /// <summary>
    /// The connection a send may use: during a perform that is not connect-only, the one its frames flow on
    /// (<see cref="PerformConnection" />), as curl 8.22.0's <c>curl_ws_send</c> writes to <c>data-&gt;conn</c> from the
    /// write callback (upstream test2301, BL-2710); otherwise as <see cref="UsableConnection" /> answers.
    /// </summary>
    /// <param name="live">The connection when the answer is <see cref="CurlCode.Ok" />.</param>
    /// <returns><see cref="CurlCode.Ok" />, <see cref="CurlCode.UnsupportedProtocol" /> or <see cref="CurlCode.BadFunctionArgument" />.</returns>
    private CurlCode SendableConnection(out IConnection? live)
    {
        if (!isConnectOnly() && PerformConnection.Connection is { } performing)
        {
            live = performing;
            return CurlCode.Ok;
        }

        return UsableConnection(out live);
    }

    /// <summary>The connection a receive or send may use, or why there is none.</summary>
    /// <param name="live">The upgraded connection when the answer is <see cref="CurlCode.Ok" />.</param>
    /// <returns><see cref="CurlCode.Ok" />, <see cref="CurlCode.UnsupportedProtocol" /> or <see cref="CurlCode.BadFunctionArgument" />.</returns>
    private CurlCode UsableConnection(out IConnection? live)
    {
        live = connection;
        if (!isConnectOnly())
        {
            return CurlCode.UnsupportedProtocol;
        }

        return live is null ? CurlCode.BadFunctionArgument : CurlCode.Ok;
    }

    /// <summary>
    /// Takes the read that has completed and decodes its bytes, or starts one: <see cref="CurlCode.Ok" /> once a run of
    /// payload is waiting, <see cref="CurlCode.Again" /> while none is, <see cref="CurlCode.GotNothing" /> when the
    /// server closed the connection, <see cref="CurlCode.RecvError" /> when the read failed or the frames broke the
    /// protocol, and the same failure on every receive after it.
    /// </summary>
    /// <param name="live">The upgraded connection.</param>
    /// <returns>The receive's code.</returns>
    private async ValueTask<CurlCode> ReadMoreAsync(IConnection live)
    {
        if (streamFailure is { } failed)
        {
            return failed;
        }

        pendingRead ??= StartRead(live);
        if (!pendingRead.IsCompleted)
        {
            return CurlCode.Again;
        }

        Task<int> read = pendingRead;
        pendingRead = null;
        return await TakeReadAsync(read).ConfigureAwait(false);
    }

    /// <summary>Decodes the bytes of a completed read, answering as <see cref="ReadMoreAsync" /> does.</summary>
    /// <param name="read">The completed read.</param>
    /// <returns>The receive's code.</returns>
    private async ValueTask<CurlCode> TakeReadAsync(Task<int> read)
    {
        int count;
        try
        {
            count = await read.ConfigureAwait(false);
        }
        catch (IOException)
        {
            return CurlCode.RecvError;
        }

        if (count == 0)
        {
            return CurlCode.GotNothing;
        }

        Decode(readBuffer.AsMemory(0, count));
        return runs.Count > 0 ? CurlCode.Ok : streamFailure ?? CurlCode.Again;
    }

    private Task<int> StartRead(IConnection live)
    {
        readBuffer = new byte[ReadSize];
        return live.ReadAsync(readBuffer, CancellationToken.None).AsTask();
    }

    /// <summary>
    /// Decodes <paramref name="received" />, queueing its runs of payload, keeping a protocol violation as the stream's
    /// failure and owing a pong for the last ping completed in it unless pings go unanswered, in place of any pong owed
    /// before, as <c>ws_enc_add_cntrl</c> keeps one (<see cref="ManagedEasyWebSocketSender.QueuePong" />). Pings go
    /// unanswered under <c>CURLWS_NOAUTOPONG</c> or <c>CURLWS_RAW_MODE</c>, and only then are their runs queued: an
    /// answered ping is never handed over, as <c>lib/ws.c</c>'s <c>ws_client_collect</c> keeps it from the application
    /// (upstream test2708).
    /// </summary>
    /// <param name="received">The bytes received.</param>
    private void Decode(ReadOnlyMemory<byte> received)
    {
        WsDecodedFrames decoded = decoder.Decode(received.Span);
        bool answersPings = (options() & SilencesPongs) == 0;
        QueueRuns(decoded, answersPings);
        if (decoded.CompletedPing is { } ping && answersPings)
        {
            sender.QueuePong(ping);
        }
    }

    /// <summary>
    /// Queues the runs of <paramref name="decoded" /> to be handed over, leaving out a ping's when
    /// <paramref name="answersPings" />, and keeps a protocol violation as the stream's failure.
    /// </summary>
    /// <param name="decoded">What one decode gave.</param>
    /// <param name="answersPings">Whether received pings are answered with a pong.</param>
    private void QueueRuns(WsDecodedFrames decoded, bool answersPings)
    {
        foreach (WsFrameRun run in decoded.Runs.Where(run => !answersPings || run.Opcode != WsOpcode.Ping))
        {
            runs.Enqueue(run);
        }

        if (decoded.ViolationMessage is not null)
        {
            streamFailure = CurlCode.RecvError;
        }
    }


    /// <summary>
    /// Hands over as much of the first waiting run as <paramref name="buffer" /> holds, with its frame's bits, the
    /// offset of the bytes in the frame and the frame's bytes still to come, and keeps that frame for
    /// <see cref="CurrentFrame" />.
    /// </summary>
    /// <param name="buffer">Where the bytes go.</param>
    /// <returns>The receive's result.</returns>
    private CurlWebSocketReceiveResult Deliver(Span<byte> buffer)
    {
        WsFrameRun run = runs.Peek();
        ReadOnlySpan<byte> left = run.Payload.Span[deliveredOfRun..];
        int count = Math.Min(left.Length, buffer.Length);
        left[..count].CopyTo(buffer);
        long offset = run.Offset + deliveredOfRun;
        deliveredOfRun += count;
        int remaining = run.Payload.Length - deliveredOfRun;
        CurlWebSocketFlags flags = WebSocketFrameFlags.Of(run, messageType);
        if ((flags & WebSocketFrameFlags.MessageTypes) != 0)
        {
            messageType = flags & WebSocketFrameFlags.MessageTypes;
        }

        if (remaining == 0)
        {
            runs.Dequeue();
            deliveredOfRun = 0;
        }

        CurlWebSocketFrame frame = new(0, flags, offset, run.BytesLeft + remaining, count);
        receivedFrame = frame;
        return new CurlWebSocketReceiveResult(CurlCode.Ok, count, frame);
    }

    /// <summary>The frame of a run a perform wrote whole: its bits, its offset, the frame's bytes after it and its length.</summary>
    /// <param name="written">The run written.</param>
    /// <param name="messageOpcode">The opcode of the data message the run is part of.</param>
    /// <returns>The frame <c>curl_ws_meta</c> answers.</returns>
    private static CurlWebSocketFrame PerformFrameOf(WsFrameRun written, WsOpcode messageOpcode)
    {
        CurlWebSocketFlags messageType = messageOpcode == WsOpcode.Binary ? CurlWebSocketFlags.Binary : CurlWebSocketFlags.Text;
        return new CurlWebSocketFrame(0, WebSocketFrameFlags.Of(written, messageType), written.Offset, written.BytesLeft, written.Payload.Length);
    }
}
