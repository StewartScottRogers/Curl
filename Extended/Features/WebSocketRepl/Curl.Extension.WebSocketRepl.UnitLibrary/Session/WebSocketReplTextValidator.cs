using System.Text;
using Curl.WebSocket;

namespace Curl.Extension.WebSocketRepl.Session;

/// <summary>
/// Checks that every text message a server sends is valid UTF-8 (RFC 6455 section 8.1), run by run, so a character
/// split between two runs or two fragments is judged whole. Binary messages and control frames are not checked.
/// </summary>
internal sealed class WebSocketReplTextValidator
{
    private readonly Decoder decoder = new UTF8Encoding(false, true).GetDecoder();

    private bool isTextMessage;

    /// <summary>Takes one run of a received frame's payload.</summary>
    /// <param name="run">The run, as the frame decoder gave it.</param>
    /// <returns><see langword="false" /> when the run is part of a text message that is not valid UTF-8, otherwise <see langword="true" />.</returns>
    public bool IsValid(WsFrameRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (run.Opcode is WsOpcode.Ping or WsOpcode.Pong or WsOpcode.Close)
        {
            return true;
        }

        if (run.Opcode != WsOpcode.Continuation)
        {
            isTextMessage = run.Opcode == WsOpcode.Text;
        }

        return !isTextMessage || IsValidText(run.Payload.Span, run.IsFinal && run.BytesLeft == 0);
    }

    // A message that ends in the middle of a character fails too, which is why the last run flushes the decoder.
    private bool IsValidText(ReadOnlySpan<byte> bytes, bool isMessageEnd)
    {
        try
        {
            decoder.GetChars(bytes, new char[bytes.Length + 1], isMessageEnd);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
