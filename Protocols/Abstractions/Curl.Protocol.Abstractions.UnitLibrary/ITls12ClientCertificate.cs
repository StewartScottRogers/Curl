namespace Curl.Protocol.Abstractions;

/// <summary>
/// The client certificate a handler presents in a TLS 1.2 or DTLS 1.2 handshake it runs itself, with the key that signs its
/// CertificateVerify (RFC 5246 sections 7.4.6 and 7.4.8).
/// </summary>
public interface ITls12ClientCertificate
{
    /// <summary>Gets the DER certificates to send, the client's own first.</summary>
    IReadOnlyList<byte[]> CertificateChain { get; }

    /// <summary>Tells whether the certificate's key can sign a TLS 1.2 CertificateVerify with a signature scheme.</summary>
    /// <param name="signatureScheme">The scheme's code point, from the server's CertificateRequest.</param>
    /// <returns><see langword="true" /> when it can.</returns>
    bool CanSign(ushort signatureScheme);

    /// <summary>Signs the handshake messages a CertificateVerify covers.</summary>
    /// <param name="signatureScheme">A scheme <see cref="CanSign" /> accepts.</param>
    /// <param name="handshakeMessages">Every handshake message so far.</param>
    /// <returns>The signature.</returns>
    byte[] Sign(ushort signatureScheme, byte[] handshakeMessages);
}
