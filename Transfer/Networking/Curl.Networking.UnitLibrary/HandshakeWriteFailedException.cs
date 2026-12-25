namespace Curl.Networking;

/// <summary>
/// A TLS handshake that ended because the connection failed one of its writes. <see cref="TlsFailureMessages" /> words it
/// <c>Send failure: </c>, as curl's socket filter does, where any other failure of the connection is a read's (BL-7357).
/// </summary>
/// <param name="failure">What the handshake threw.</param>
internal sealed class HandshakeWriteFailedException(Exception failure) : IOException(failure.Message, failure)
{
    /// <summary>Gives a failed handshake's failure, as this exception when the connection failed a write.</summary>
    /// <param name="failure">What the handshake threw.</param>
    /// <param name="transport">The stream the handshake ran over.</param>
    /// <returns><paramref name="failure" />, or this exception with it inside.</returns>
    internal static Exception Of(Exception failure, ConnectionStream transport) =>
        transport.HasWriteFailed ? new HandshakeWriteFailedException(failure) : failure;
}
