namespace Curl.Protocol.Abstractions;

/// <summary>
/// The client certificate a handler presents in a TLS 1.2, DTLS 1.2 or QUIC handshake it runs itself, with the key that signs
/// its CertificateVerify (RFC 5246 sections 7.4.6 and 7.4.8, RFC 8446 sections 4.4.2 and 4.4.3).
/// </summary>
public interface IOwnHandshakeClientCertificate
{
    /// <summary>Gets the DER certificates to send, the client's own first.</summary>
    IReadOnlyList<byte[]> CertificateChain { get; }

    /// <summary>Tells whether the certificate's key can sign the handshake's CertificateVerify with a signature scheme.</summary>
    /// <param name="signatureScheme">The scheme's code point, from the server's CertificateRequest.</param>
    /// <returns><see langword="true" /> when it can.</returns>
    bool CanSign(ushort signatureScheme);

    /// <summary>Signs what a CertificateVerify covers.</summary>
    /// <param name="signatureScheme">A scheme <see cref="CanSign" /> accepts.</param>
    /// <param name="content">In TLS 1.2 every handshake message so far; in TLS 1.3 the content RFC 8446 section 4.4.3 lays out.</param>
    /// <returns>The signature.</returns>
    byte[] Sign(ushort signatureScheme, byte[] content);
}
