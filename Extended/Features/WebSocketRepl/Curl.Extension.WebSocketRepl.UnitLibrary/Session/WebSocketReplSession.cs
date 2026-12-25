using System.Buffers;
using System.Buffers.Binary;
using System.Text.Unicode;
using Curl.Protocol.Abstractions;
using Curl.WebSocket;

namespace Curl.Extension.WebSocketRepl.Session;

/// <summary>
/// An interactive WebSocket session over a connection whose opening handshake has succeeded: each typed line
/// is sent as a masked frame (<see cref="WebSocketReplLine" />), each received message is shown, each ping is
/// answered with a pong (RFC 6455 sections 5.5.2 and 5.5.3), and the closing handshake ends it (sections 5.5.1
/// and 7).
/// </summary>
/// <remarks>
/// Lines are read and frames received at the same time: <see cref="WebSocketReplLineReader" /> awaits each line
/// on a thread-pool thread, so a reader that blocks its caller, as standard input does, holds up no frame. A line
/// still awaited when the session ends, or one the closed session can no longer send, stays with the line reader
/// for the next session. Frames that came with the handshake are handled before the first line is read. The
/// end of input sends a close with code 1000, as <c>/close</c> does, and the session then reads on until the
/// server answers it or the connection ends. A close from the server is answered with its own status code (1007
/// when its reason is not UTF-8, or a text message is not UTF-8, section 8.1, and 1002 when its code may not be sent or it is one byte, sections 5.5.1 and 7.4.1) and ends the session at once. After its close the client sends
/// only pongs.
/// </remarks>
/// <param name="connection">The connection, its opening handshake done.</param>
/// <param name="randomSource">Supplies each sent frame's mask.</param>
public sealed class WebSocketReplSession(IConnection connection, IWebSocketRandomSource randomSource) : IDisposable
{
    private const string InvalidCloseReasonMessage = "[WS] close reason is not UTF-8";

    private const string InvalidCloseCodeMessage = "[WS] close status code is not allowed on the wire";

    private const string InvalidTextMessage = "[WS] text message is not UTF-8";

    private static readonly byte[] ProtocolError = [0x03, 0xEA];

    private static readonly (int First, int Last)[] AllowedStatusCodeRanges = [(1000, 1003), (1007, 1014), (3000, 4999)];

    private static readonly byte[] InvalidPayloadData = [0x03, 0xEF];

    private readonly SemaphoreSlim sending = new(1, 1);

    private readonly WsFrameMetadataDecoder decoder = new();

    private readonly WebSocketReplTextValidator textValidator = new();

    private readonly ArrayBufferWriter<byte> closePayload = new();

    private readonly ArrayBufferWriter<byte> pingPayload = new();

    private bool isCloseSent;

    /// <summary>Runs the session until it closes or the connection ends.</summary>
    /// <param name="lines">The typed lines, which may outlive this session.</param>
    /// <param name="output">Where received messages are shown, the transfer's output in the console.</param>
    /// <param name="alreadyReceived">Frames the server sent with its handshake response (<c>AlreadyReceived</c>).</param>
    /// <param name="cancellationToken">Cancels the session.</param>
    /// <returns>Why the session ended.</returns>
    public async Task<WebSocketReplOutcome> RunAsync(
        WebSocketReplLineReader lines, Stream output, ReadOnlyMemory<byte> alreadyReceived, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(output);
        using CancellationTokenSource inputStop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        // Receiving starts first, so what came with the handshake is answered before any line or end of input.
        Task<WebSocketReplOutcome> receiving = ReceiveAsync(new WebSocketReplOutput(output), alreadyReceived, cancellationToken);
        Task sendingLines = SendLinesAsync(lines, inputStop.Token);

        // Waits for receiving to end however it ends, then stops the lines before passing on its outcome or fault.
        await Task.WhenAny(receiving).ConfigureAwait(false);
        await inputStop.CancelAsync().ConfigureAwait(false);
        await AwaitStoppedAsync(sendingLines).ConfigureAwait(false);
        return await receiving.ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Dispose() => sending.Dispose();

    private static async Task AwaitStoppedAsync(Task sendingLines)
    {
        try
        {
            await sendingLines.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The session ended while a line was awaited.
        }
        catch (IOException)
        {
            // A frame could not be sent because the peer had gone (the end of input's close, typically, sent as the server ended
            // the connection). Receiving has already ended, and its outcome or fault says how the connection ended (BL-6738).
        }
    }

    // Sends each line until a close has been sent. A line the closed session cannot send is not used up.
    private async Task SendLinesAsync(WebSocketReplLineReader lines, CancellationToken cancellationToken)
    {
        bool isNextLineWanted = true;
        while (isNextLineWanted)
        {
            await lines.OfferNextLineAsync(
                async line =>
                {
                    // The end of input closes as /close does.
                    (WsOpcode opcode, byte[] payload) = line is null
                        ? (WsOpcode.Close, WebSocketReplLine.NormalClosure)
                        : WebSocketReplLine.Read(line);
                    bool isSent = await SendAsync(opcode, payload, cancellationToken).ConfigureAwait(false);
                    isNextLineWanted = isSent & (opcode != WsOpcode.Close);
                    return isSent;
                },
                cancellationToken).ConfigureAwait(false);
        }
    }

    // Sends one frame, unless the close has been sent and this is not a pong: after its close an endpoint sends
    // no data frame and no second close (section 5.5.1), and this one sends no ping either.
    private async ValueTask<bool> SendAsync(WsOpcode opcode, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        await sending.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (isCloseSent && opcode != WsOpcode.Pong)
            {
                return false;
            }

            isCloseSent |= opcode == WsOpcode.Close;
            byte[] frame = WsFrameEncoder.Encode(opcode, payload.Span, randomSource);
            await connection.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            sending.Release();
        }
    }

    private async Task<WebSocketReplOutcome> ReceiveAsync(WebSocketReplOutput output, ReadOnlyMemory<byte> alreadyReceived, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[16384];
        ReadOnlyMemory<byte> received = alreadyReceived;
        while (true)
        {
            WebSocketReplOutcome? outcome = await HandleAsync(decoder.Decode(received.Span), output, cancellationToken).ConfigureAwait(false);
            if (outcome is not null)
            {
                return outcome;
            }

            int read = await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                // A connection that ends inside a frame has failed, not ended (RFC 6455 section 5.2; ADR-1037).
                return decoder.EndsInsideFrame
                    ? new WebSocketReplOutcome(WebSocketReplEnding.ProtocolViolation, WsFrameDecoder.IncompleteFrameMessage)
                    : new WebSocketReplOutcome(WebSocketReplEnding.ConnectionEnded, null);
            }

            received = buffer.AsMemory(0, read);
        }
    }

    private async ValueTask<WebSocketReplOutcome?> HandleAsync(WsDecodedFrames decoded, WebSocketReplOutput output, CancellationToken cancellationToken)
    {
        foreach (WsFrameRun run in decoded.Runs)
        {
            if (!textValidator.IsValid(run))
            {
                return await FailAsync(InvalidPayloadData, InvalidTextMessage, cancellationToken).ConfigureAwait(false);
            }

            if (await HandleRunIsCloseEndAsync(run, output, cancellationToken).ConfigureAwait(false))
            {
                return await EndOnServerCloseAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        return decoded.ViolationMessage is { } violation
            ? await FailAsync(ProtocolError, violation, cancellationToken).ConfigureAwait(false)
            : null;
    }

    // Shows a message's run, answers a ping's or keeps a close frame's; true once the close frame has ended.
    private async ValueTask<bool> HandleRunIsCloseEndAsync(WsFrameRun run, WebSocketReplOutput output, CancellationToken cancellationToken)
    {
        if (run.Opcode == WsOpcode.Ping)
        {
            await AnswerPingRunAsync(run, cancellationToken).ConfigureAwait(false);
            return false;
        }

        if (run.Opcode != WsOpcode.Close)
        {
            await output.ShowAsync(run, cancellationToken).ConfigureAwait(false);
            return false;
        }

        closePayload.Write(run.Payload.Span);
        return run.BytesLeft == 0;
    }

    // Keeps a ping's run and, once its frame has ended, sends the pong with its payload. Every ping gets one, in
    // order, so the decoder's CompletedPing, which names only a read's last ping, is not used.
    private async ValueTask AnswerPingRunAsync(WsFrameRun run, CancellationToken cancellationToken)
    {
        pingPayload.Write(run.Payload.Span);
        if (run.BytesLeft == 0)
        {
            await SendAsync(WsOpcode.Pong, pingPayload.WrittenMemory, cancellationToken).ConfigureAwait(false);
            pingPayload.ResetWrittenCount();
        }
    }

    // A status code must be one section 7.4 allows on the wire (a protocol error otherwise), and a close reason
    // follows it and must be UTF-8 (sections 5.5.1 and 8.1).
    private ValueTask<WebSocketReplOutcome> EndOnServerCloseAsync(CancellationToken cancellationToken)
    {
        if (!IsCloseStatusAcceptable(closePayload.WrittenSpan))
        {
            return FailAsync(ProtocolError, InvalidCloseCodeMessage, cancellationToken);
        }

        return Utf8.IsValid(closePayload.WrittenSpan[Math.Min(2, closePayload.WrittenCount)..])
            ? AnswerCloseAsync(cancellationToken)
            : FailAsync(InvalidPayloadData, InvalidCloseReasonMessage, cancellationToken);
    }

    // Section 7.4.1: 1000-1003 and 1007-1014 are defined, 3000-4999 are registered or private; everything else,
    // including 1004, 1005, 1006, 1015 and the unassigned ranges, must not appear in a close frame.
    // A close frame carries no status code or a whole two-byte one; one byte is a protocol error (section 5.5.1).
    private static bool IsCloseStatusAcceptable(ReadOnlySpan<byte> payload) =>
        payload.Length == 0 || (payload.Length >= 2 && IsStatusCodeAllowedOnTheWire(payload));

    private static bool IsStatusCodeAllowedOnTheWire(ReadOnlySpan<byte> payload)
    {
        int code = BinaryPrimitives.ReadUInt16BigEndian(payload);
        return AllowedStatusCodeRanges.Any(range => code >= range.First && code <= range.Last);
    }

    // Answers with the status code the server's close carried, or with none when it carried none (section 5.5.1).
    private async ValueTask<WebSocketReplOutcome> AnswerCloseAsync(CancellationToken cancellationToken)
    {
        byte[] statusCode = closePayload.WrittenCount >= 2 ? closePayload.WrittenSpan[..2].ToArray() : [];
        bool isAnswer = await SendAsync(WsOpcode.Close, statusCode, cancellationToken).ConfigureAwait(false);
        return new WebSocketReplOutcome(isAnswer ? WebSocketReplEnding.ClosedByServer : WebSocketReplEnding.ClosedByClient, null);
    }

    private async ValueTask<WebSocketReplOutcome> FailAsync(byte[] statusCode, string violation, CancellationToken cancellationToken)
    {
        await SendAsync(WsOpcode.Close, statusCode, cancellationToken).ConfigureAwait(false);
        return new WebSocketReplOutcome(WebSocketReplEnding.ProtocolViolation, violation);
    }
}
