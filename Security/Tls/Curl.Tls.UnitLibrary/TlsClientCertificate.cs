namespace Curl.Tls;

/// <summary>The certificate the client presents when the server asks for one, and the key that signs its CertificateVerify.</summary>
/// <param name="CertificateChain">The DER certificates, leaf first.</param>
/// <param name="SigningKey">The leaf's private key.</param>
public sealed record TlsClientCertificate(IReadOnlyList<byte[]> CertificateChain, TlsSigningKey SigningKey)
{
    /// <summary>
    /// Gets whether the caller refuses to send <see cref="CertificateChain" />: a handshake whose server asks for a certificate
    /// this one fits then ends with an <c>internal_error</c> alert and <see cref="TlsHandshakeFailure.ClientCertificateChainRefused" />,
    /// as OpenSSL ends one whose chain holds a certificate below its security level (ADR-1734).
    /// </summary>
    public bool IsChainRefused { get; init; }
}
