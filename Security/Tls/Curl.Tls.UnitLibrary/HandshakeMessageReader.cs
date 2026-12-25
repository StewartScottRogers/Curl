namespace Curl.Tls;

/// <summary>
/// Frames handshake messages out of the bytes a record layer or QUIC CRYPTO frames
/// deliver: one message at a time, reporting when more bytes are needed before the next
/// message is whole.
/// </summary>
public static class HandshakeMessageReader
{
    /// <summary>Reads the handshake message at the start of <paramref name="buffer" />.</summary>
    /// <param name="buffer">Handshake bytes, starting at a message header.</param>
    /// <returns>
    /// The message and the bytes it took; <see cref="HandshakeMessageReadStatus.NeedMoreBytes" />
    /// when the header or body is not all there yet; or
    /// <see cref="TlsAlertDescription.UnexpectedMessage" /> for an unknown message type.
    /// </returns>
    public static HandshakeMessageReadResult Read(ReadOnlySpan<byte> buffer) => Read(buffer, static (_, _) => null);

    /// <summary>
    /// Reads the handshake message at the start of <paramref name="buffer" />, unless its header alone shows that the
    /// client refuses it, whether or not its body has arrived.
    /// </summary>
    /// <param name="buffer">Handshake bytes, starting at a message header.</param>
    /// <param name="refusalOf">Judges the type and body length the header names: the alert to refuse them with, or <see langword="null" /> to read the message.</param>
    /// <returns>As <see cref="Read(ReadOnlySpan{byte})" />, or the alert <paramref name="refusalOf" /> gave.</returns>
    internal static HandshakeMessageReadResult Read(ReadOnlySpan<byte> buffer, Func<HandshakeType, int, TlsAlertDescription?> refusalOf)
    {
        if (buffer.Length < HandshakeMessage.HeaderLength)
        {
            return HandshakeMessageReadResult.NeedMoreBytes;
        }

        HandshakeType type = (HandshakeType)buffer[0];
        if (!Enum.IsDefined(type))
        {
            return HandshakeMessageReadResult.Failure(TlsAlertDescription.UnexpectedMessage);
        }

        int length = (buffer[1] << 16) | (buffer[2] << 8) | buffer[3];
        if (refusalOf(type, length) is { } refusal)
        {
            return HandshakeMessageReadResult.Failure(refusal);
        }

        int total = HandshakeMessage.HeaderLength + length;
        return buffer.Length < total
            ? HandshakeMessageReadResult.NeedMoreBytes
            : HandshakeMessageReadResult.Complete(new HandshakeMessage(type, buffer[HandshakeMessage.HeaderLength..total].ToArray()), total);
    }
}
