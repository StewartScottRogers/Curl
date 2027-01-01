using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>Lets a handler that runs its own TLS 1.2 or DTLS 1.2 handshake present the client certificate the TLS options give (ADR-2054).</summary>
/// <param name="certificate">The certificate and its key.</param>
internal sealed class OwnTls12HandshakeClientCertificate(TlsClientCertificate certificate) : ITls12ClientCertificate
{
    /// <inheritdoc />
    public IReadOnlyList<byte[]> CertificateChain => certificate.CertificateChain;

    /// <summary>Gives the certificate to present, or <see langword="null" /> for none.</summary>
    /// <param name="certificate">The certificate, or <see langword="null" />.</param>
    /// <returns>The certificate for the handler.</returns>
    internal static OwnTls12HandshakeClientCertificate? Of(TlsClientCertificate? certificate) =>
        certificate is null ? null : new OwnTls12HandshakeClientCertificate(certificate);

    /// <summary>Tells whether the key can sign with a scheme; a chain OpenSSL refuses to send signs with none (ADR-1734).</summary>
    /// <param name="signatureScheme">The scheme's code point.</param>
    /// <returns><see langword="true" /> when it can.</returns>
    public bool CanSign(ushort signatureScheme) => !certificate.IsChainRefused && certificate.SigningKey.CanSignTls12(signatureScheme);

    /// <inheritdoc />
    public byte[] Sign(ushort signatureScheme, byte[] handshakeMessages) => certificate.SigningKey.SignTls12(signatureScheme, handshakeMessages);
}
