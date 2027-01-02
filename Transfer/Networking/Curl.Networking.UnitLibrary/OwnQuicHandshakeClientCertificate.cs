using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>Lets a handler that runs its own QUIC handshake present the client certificate the TLS options give (ADR-2057).</summary>
/// <param name="certificate">The certificate and its key.</param>
internal sealed class OwnQuicHandshakeClientCertificate(TlsClientCertificate certificate) : IOwnHandshakeClientCertificate
{
    /// <inheritdoc />
    public IReadOnlyList<byte[]> CertificateChain => certificate.CertificateChain;

    /// <summary>Tells whether the key can sign with a TLS 1.3 scheme; a chain OpenSSL refuses to send signs with none (ADR-1734).</summary>
    /// <param name="signatureScheme">The scheme's code point.</param>
    /// <returns><see langword="true" /> when it can.</returns>
    public bool CanSign(ushort signatureScheme) => !certificate.IsChainRefused && certificate.SigningKey.CanSignTls13(signatureScheme);

    /// <inheritdoc />
    public byte[] Sign(ushort signatureScheme, byte[] content) => certificate.SigningKey.Sign(signatureScheme, content);
}
