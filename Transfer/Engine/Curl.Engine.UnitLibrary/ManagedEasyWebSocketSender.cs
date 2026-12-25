using Curl.Api.Codes;
using Curl.Api.EngineContracts.WebSocket;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// The send side of <see cref="ManagedEasyWebSocket" />, as curl 8.24.0's <c>lib/ws.c</c> encoder: a frame is encoded
/// into a <see cref="WebSocketSendBuffer" /> and written as far as the connection takes it without waiting
/// (<see cref="IConnection.WriteWithoutBlockingAsync" />), so <c>curl_ws_send</c> answers <see cref="CurlCode.Again" />
/// when not even the head and one payload byte went out, and otherwise <see cref="CurlCode.Ok" /> with the payload bytes
/// written; a frame partly sent is finished by the calls after it before a new one starts. A received ping's pong
/// waits, the newest only, until no frame has payload left to encode, then goes into the buffer behind it
/// (<c>ws_enc_add_pending</c>), and a receive writes it out. From a perform's write callback every write waits until
/// the connection took all of it, as <c>lib/ws.c</c> blocks inside a callback (BL-6867, ADR-1653).
/// </summary>
/// <param name="randomSource">Supplies each frame's mask.</param>
internal sealed class ManagedEasyWebSocketSender(IWebSocketRandomSource randomSource)
{
    private readonly WebSocketSendBuffer sendBuffer = new();

    /// <summary>The payload of the pong owed for the last ping received, as <c>ws-&gt;pending</c>, or <see langword="null" />.</summary>
    private byte[]? pendingPong;

    private bool continuesSentMessage;

    /// <summary>The payload bytes of the frame being sent still to encode, as <c>ws-&gt;enc.payload_remain</c>.</summary>
    private long frameLeft;

    /// <summary>The payload bytes of the frame being sent already encoded, which places the next part's mask.</summary>
    private long frameOffset;

    private byte[] frameMask = [];

    /// <summary>The payload bytes of the current call encoded but not yet reported sent, as <c>ws-&gt;sendbuf_payload</c>.</summary>
    private int bufferedPayload;

    /// <summary>Where the data frame bytes buffered so far end, as <c>ws-&gt;data_end</c>.</summary>
    private long dataEnd;

    /// <summary>Where the last pong buffered ends, as <c>ws-&gt;control_end</c>.</summary>
    private long controlEnd;

    /// <summary>Whether a send started a frame and has not answered <see cref="CurlCode.Ok" /> for it, as <c>ws-&gt;send_unreported</c>.</summary>
    private bool sendUnreported;

    /// <summary>
    /// <c>ws_enc_send</c>: continues the frame being sent while it has payload left or bytes unreported, refusing a part
    /// shorter than the payload already buffered or longer than the frame has left with
    /// <see cref="CurlCode.BadFunctionArgument" />; else, once the bytes still buffered are written, starts one from
    /// <paramref name="flags" /> announcing <paramref name="fragmentSize" /> bytes under <c>CURLWS_OFFSET</c> and
    /// <paramref name="buffer" />'s length otherwise; then writes what the connection takes.
    /// </summary>
    /// <param name="live">The connection.</param>
    /// <param name="waits">Whether each write waits until the connection took all of it.</param>
    /// <param name="buffer">The frame's payload, or its next part.</param>
    /// <param name="fragmentSize">The whole payload's size under <c>CURLWS_OFFSET</c>.</param>
    /// <param name="flags">The frame's bits.</param>
    /// <returns>The send's result.</returns>
    public async ValueTask<CurlWebSocketSendResult> SendFrameAsync(IConnection live, bool waits, ReadOnlyMemory<byte> buffer, long fragmentSize, CurlWebSocketFlags flags)
    {
        CurlCode ready = IsFrameOngoing
            ? ContinuationRefusalOf(buffer.Length)
            : await StartSentFrameAsync(live, waits, buffer.Length, fragmentSize, flags).ConfigureAwait(false);
        return ready == CurlCode.Ok
            ? await SendPayloadAsync(live, waits, buffer).ConfigureAwait(false)
            : new CurlWebSocketSendResult(ready, 0);
    }

    /// <summary>
    /// <c>curl_ws_send</c> under <c>CURLWS_RAW_MODE</c>: once the bytes still buffered are written, refuses any bit or
    /// fragment size with <see cref="CurlCode.BadFunctionArgument" /> and writes <paramref name="buffer" /> unframed,
    /// as far as the connection takes it: <see cref="CurlCode.Again" /> when it took none.
    /// </summary>
    /// <param name="live">The connection.</param>
    /// <param name="waits">Whether each write waits until the connection took all of it.</param>
    /// <param name="buffer">The bytes to write.</param>
    /// <param name="fragmentSize">Must be 0.</param>
    /// <param name="flags">Must be <see cref="CurlWebSocketFlags.None" />.</param>
    /// <returns>The send's result.</returns>
    public async ValueTask<CurlWebSocketSendResult> SendRawAsync(IConnection live, bool waits, ReadOnlyMemory<byte> buffer, long fragmentSize, CurlWebSocketFlags flags)
    {
        CurlCode flushed = await FlushAsync(live, waits).ConfigureAwait(false);
        if (flushed != CurlCode.Ok)
        {
            return new CurlWebSocketSendResult(flushed, 0);
        }

        if (fragmentSize != 0 || flags != CurlWebSocketFlags.None)
        {
            return new CurlWebSocketSendResult(CurlCode.BadFunctionArgument, 0);
        }

        return buffer.IsEmpty ? new CurlWebSocketSendResult(CurlCode.Ok, 0) : ResultOfRawWrite(await WriteSomeAsync(live, waits, buffer).ConfigureAwait(false));
    }

    /// <summary>
    /// <c>curl_ws_start_frame</c> on a connect-only connection: refuses as <see cref="FrameRefusalOf" /> does, else
    /// buffers the frame's head, which the following sends' payload fills, and writes what the connection takes now.
    /// </summary>
    /// <param name="live">The connection.</param>
    /// <param name="flags">The frame's bits.</param>
    /// <param name="frameLength">The frame's whole payload size.</param>
    /// <returns>Whether the frame started; <see cref="CurlCode.SendError" /> when the connection failed a write.</returns>
    public async ValueTask<CurlCode> StartFrameAsync(IConnection live, CurlWebSocketFlags flags, long frameLength)
    {
        CurlCode started = AppendHead(flags, frameLength);
        if (started != CurlCode.Ok)
        {
            return started;
        }

        return await FlushAsync(live, waits: false).ConfigureAwait(false) == CurlCode.SendError ? CurlCode.SendError : CurlCode.Ok;
    }

    /// <summary>Owes a pong carrying <paramref name="payload" />, in place of any pong owed before, as <c>ws_enc_add_cntrl</c>.</summary>
    /// <param name="payload">The ping's payload.</param>
    public void QueuePong(ReadOnlyMemory<byte> payload) => pendingPong = payload.ToArray();

    /// <summary>
    /// What a receive writes, as <c>curl_ws_recv</c>'s closing flush: while no frame has payload left to encode and a
    /// pong is owed or not all written, the buffered bytes as far as the connection takes them.
    /// </summary>
    /// <param name="live">The connection.</param>
    /// <returns><see cref="CurlCode.Ok" />, <see cref="CurlCode.Again" /> or <see cref="CurlCode.SendError" />.</returns>
    public async ValueTask<CurlCode> FlushControlFramesAsync(IConnection live) =>
        frameLeft == 0 && (pendingPong is not null || controlEnd > sendBuffer.TakenOut)
            ? await FlushAsync(live, waits: false).ConfigureAwait(false)
            : CurlCode.Ok;

    private bool IsFrameOngoing => frameLeft > 0 || bufferedPayload > 0 || dataEnd > sendBuffer.TakenOut || sendUnreported;

    private static CurlWebSocketSendResult ResultOfRawWrite(int written) => written switch
    {
        < 0 => new CurlWebSocketSendResult(CurlCode.SendError, 0),
        0 => new CurlWebSocketSendResult(CurlCode.Again, 0),
        _ => new CurlWebSocketSendResult(CurlCode.Ok, written),
    };

    private CurlCode ContinuationRefusalOf(int length) =>
        length < bufferedPayload || length > frameLeft + bufferedPayload ? CurlCode.BadFunctionArgument : CurlCode.Ok;

    /// <summary>
    /// Starts the frame of a send: <see cref="CurlCode.BadFunctionArgument" /> for a payload longer than the frame
    /// announces, the flush's code while buffered bytes cannot all be written, else as <see cref="AppendHead" />.
    /// </summary>
    private async ValueTask<CurlCode> StartSentFrameAsync(IConnection live, bool waits, int length, long fragmentSize, CurlWebSocketFlags flags)
    {
        long frameLength = (flags & CurlWebSocketFlags.Offset) != 0 ? fragmentSize : length;
        if (frameLength >= 0 && length > frameLength)
        {
            return CurlCode.BadFunctionArgument;
        }

        CurlCode flushed = await FlushAsync(live, waits).ConfigureAwait(false);
        if (flushed != CurlCode.Ok)
        {
            return flushed;
        }

        CurlCode started = AppendHead(flags, frameLength);
        sendUnreported = started == CurlCode.Ok;
        return started;
    }

    /// <summary>
    /// <c>ws_enc_write_head</c>: refuses as <see cref="FrameRefusalOf" /> does, else buffers any pong owed and then the
    /// frame's head, keeping its mask and length for its payload.
    /// </summary>
    private CurlCode AppendHead(CurlWebSocketFlags flags, long frameLength)
    {
        CurlCode refusal = FrameRefusalOf(flags, frameLength, out WsOpcode opcode, out bool isFinal);
        if (refusal != CurlCode.Ok)
        {
            return refusal;
        }

        AppendPendingPong();
        byte[] head = WsFrameEncoder.EncodeHead(opcode, isFinal, frameLength, randomSource);
        sendBuffer.Append(head);
        dataEnd = sendBuffer.AppendedEnd;
        frameMask = head[^WsFrameEncoder.MaskLength..];
        frameLeft = frameLength;
        frameOffset = 0;
        continuesSentMessage = opcode is WsOpcode.Close or WsOpcode.Ping or WsOpcode.Pong ? continuesSentMessage : !isFinal;
        return CurlCode.Ok;
    }

    /// <summary>
    /// Checks a frame about to start as <c>ws_enc_write_head</c> does: <see cref="CurlCode.SendError" /> for a negative
    /// length or while the frame before has payload left, <see cref="CurlCode.BadFunctionArgument" /> for bits naming
    /// no frame (<c>CURLWS_OFFSET</c> aside), <see cref="CurlCode.TooLarge" /> for a control frame over 125 bytes
    /// (CGR-123), else <see cref="CurlCode.Ok" /> with the frame's opcode and FIN bit.
    /// </summary>
    private CurlCode FrameRefusalOf(CurlWebSocketFlags flags, long frameLength, out WsOpcode opcode, out bool isFinal)
    {
        opcode = default;
        isFinal = false;
        if (frameLength < 0 || frameLeft > 0)
        {
            return CurlCode.SendError;
        }

        if (!WebSocketFrameFlags.TryFrameOf(flags & ~CurlWebSocketFlags.Offset, continuesSentMessage, out opcode, out isFinal))
        {
            return CurlCode.BadFunctionArgument;
        }

        return WsFrameEncoder.IsControlPayloadTooLong(opcode, frameLength) ? CurlCode.TooLarge : CurlCode.Ok;
    }

    /// <summary>
    /// The loop of <c>ws_enc_send</c>: encodes the part of <paramref name="buffer" /> not yet buffered, writes what the
    /// connection takes and reports the payload bytes written, until all of it is or a write stops.
    /// </summary>
    private async ValueTask<CurlWebSocketSendResult> SendPayloadAsync(IConnection live, bool waits, ReadOnlyMemory<byte> buffer)
    {
        int sent = 0;
        while (HasMoreToSend(buffer.Length))
        {
            if (buffer.Length > bufferedPayload)
            {
                EncodePayload(buffer.Span[bufferedPayload..]);
            }

            CurlCode flushed = await FlushAsync(live, waits).ConfigureAwait(false);
            if (flushed != CurlCode.Ok || bufferedPayload == 0)
            {
                return ResultOfStoppedFlush(flushed, sent);
            }

            sent += bufferedPayload;
            buffer = buffer[bufferedPayload..];
            bufferedPayload = 0;
        }

        sendUnreported = false;
        return new CurlWebSocketSendResult(CurlCode.Ok, sent);
    }

    /// <summary>Whether bytes wait to be written, payload to be reported or <paramref name="length" /> bytes to be encoded.</summary>
    private bool HasMoreToSend(int length) => !sendBuffer.IsEmpty || bufferedPayload > 0 || length > bufferedPayload;

    /// <summary>
    /// Masks <paramref name="part" /> at its offset in the frame into the buffer unless the buffer is full, as
    /// <c>ws_enc_write_payload</c> does. The buffer is full only while it holds payload of this call already, so a
    /// send never stops here with nothing buffered, where <c>ws_enc_send</c> would answer <c>CURLE_AGAIN</c> (ADR-1653).
    /// </summary>
    private void EncodePayload(ReadOnlySpan<byte> part)
    {
        if (sendBuffer.IsFull)
        {
            return;
        }

        sendBuffer.Append(WsFrameEncoder.MaskPart(part, frameMask, frameOffset));
        dataEnd = sendBuffer.AppendedEnd;
        frameOffset += part.Length;
        frameLeft -= part.Length;
        bufferedPayload += part.Length;
    }

    /// <summary>
    /// What a send answers once a flush wrote all with no payload to report, or stopped: on
    /// <see cref="CurlCode.Again" /> <see cref="CurlCode.Ok" /> with the payload bytes already written, or
    /// <see cref="CurlCode.Again" /> when none was; otherwise the flush's code.
    /// </summary>
    private CurlWebSocketSendResult ResultOfStoppedFlush(CurlCode flushed, int sent)
    {
        if (flushed == CurlCode.Again)
        {
            int written = bufferedPayload - PayloadUnwritten();
            if (written == 0)
            {
                return new CurlWebSocketSendResult(CurlCode.Again, sent);
            }

            bufferedPayload -= written;
            sendUnreported = false;
            return new CurlWebSocketSendResult(CurlCode.Ok, sent + written);
        }

        if (flushed == CurlCode.Ok)
        {
            sendUnreported = false;
        }

        return new CurlWebSocketSendResult(flushed, sent);
    }

    /// <summary>The payload bytes of this call still in the buffer, as <c>ws_payload_unsent</c>.</summary>
    private int PayloadUnwritten()
    {
        long left = dataEnd - sendBuffer.TakenOut;
        return left <= 0 ? 0 : (int)Math.Min(left, bufferedPayload);
    }

    /// <summary>
    /// <c>ws_flush</c>: buffers any pong owed while fewer than <see cref="WebSocketSendBuffer.ChunkSize" /> bytes are,
    /// then writes the buffer as far as the connection takes it, and once it is empty writes a pong still owed.
    /// </summary>
    /// <returns><see cref="CurlCode.Ok" /> once all is written, <see cref="CurlCode.Again" /> when the connection took no more, <see cref="CurlCode.SendError" /> when a write failed.</returns>
    private async ValueTask<CurlCode> FlushAsync(IConnection live, bool waits)
    {
        if (sendBuffer.Length < WebSocketSendBuffer.ChunkSize)
        {
            AppendPendingPong();
        }

        CurlCode written = await WriteBufferAsync(live, waits).ConfigureAwait(false);
        return written == CurlCode.Ok && pendingPong is not null && frameLeft == 0 ? await FlushAsync(live, waits).ConfigureAwait(false) : written;
    }

    /// <summary>Writes the buffer as far as the connection takes it.</summary>
    /// <returns><see cref="CurlCode.Ok" /> once it is empty, <see cref="CurlCode.Again" /> when the connection took no more, <see cref="CurlCode.SendError" /> when a write failed.</returns>
    private async ValueTask<CurlCode> WriteBufferAsync(IConnection live, bool waits)
    {
        while (!sendBuffer.IsEmpty)
        {
            int written = await WriteSomeAsync(live, waits, sendBuffer.Waiting).ConfigureAwait(false);
            if (written <= 0)
            {
                return written < 0 ? CurlCode.SendError : CurlCode.Again;
            }

            sendBuffer.TakeOut(written);
        }

        return CurlCode.Ok;
    }

    /// <summary>
    /// <c>ws_enc_add_pending</c>: buffers the pong owed, if any, once no frame has payload left to encode and the
    /// buffer is not full.
    /// </summary>
    private void AppendPendingPong()
    {
        if (pendingPong is null || frameLeft > 0 || sendBuffer.IsFull)
        {
            return;
        }

        sendBuffer.Append(WsFrameEncoder.Encode(WsOpcode.Pong, true, pendingPong, randomSource));
        controlEnd = sendBuffer.AppendedEnd;
        pendingPong = null;
    }

    /// <summary>
    /// Writes the front of <paramref name="bytes" />: all of it, waiting, when <paramref name="waits" />, else as much as
    /// the connection takes now.
    /// </summary>
    /// <returns>How many bytes the connection took, or -1 when the write failed with an <see cref="IOException" />.</returns>
    private static async ValueTask<int> WriteSomeAsync(IConnection live, bool waits, ReadOnlyMemory<byte> bytes)
    {
        try
        {
            if (!waits)
            {
                return await live.WriteWithoutBlockingAsync(bytes, CancellationToken.None).ConfigureAwait(false);
            }

            await live.WriteAsync(bytes, CancellationToken.None).ConfigureAwait(false);
            await live.FlushAsync(CancellationToken.None).ConfigureAwait(false);
            return bytes.Length;
        }
        catch (IOException)
        {
            return -1;
        }
    }
}
