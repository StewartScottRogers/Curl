using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Protocol.Abstractions;
using Curl.Tls;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Quic;

/// <summary>A self-signed ECDSA P-256 client certificate that signs TLS 1.3 handshakes.</summary>
internal sealed class FakeQuicClientCertificate : IOwnHandshakeClientCertificate, IDisposable
{
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private byte[][]? chain;

    /// <summary>Gets whether the certificate has been disposed.</summary>
    public bool IsDisposed { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<byte[]> CertificateChain => chain ??= [OwnCertificate()];

    /// <inheritdoc />
    public bool CanSign(ushort signatureScheme) => new EcdsaTlsSigningKey(key).CanSignTls13(signatureScheme);

    /// <inheritdoc />
    public byte[] Sign(ushort signatureScheme, byte[] content) => new EcdsaTlsSigningKey(key).Sign(signatureScheme, content);

    /// <inheritdoc />
    public void Dispose()
    {
        IsDisposed = true;
        key.Dispose();
    }

    private byte[] OwnCertificate()
    {
        using X509Certificate2 certificate = new X509CertificateRequest("CN=quic-client", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.RawData;
    }
}
