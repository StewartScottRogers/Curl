using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Protocol.Abstractions;
using Curl.Tls;
using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Extended.Protocol.Coap.Dtls.Handshake;

/// <summary>A self-signed RSA client certificate, followed in its chain by <paramref name="furtherCertificateLength" /> bytes of another one.</summary>
internal sealed class FakeTls12ClientCertificate(int furtherCertificateLength = 0) : ITls12ClientCertificate, IDisposable
{
    private readonly RSA key = RSA.Create(2048);

    private byte[][]? chain;

    /// <summary>Gets whether the certificate has been disposed.</summary>
    public bool IsDisposed { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<byte[]> CertificateChain => chain ??= furtherCertificateLength == 0 ? [OwnCertificate()] : [OwnCertificate(), new byte[furtherCertificateLength]];

    /// <inheritdoc />
    public bool CanSign(ushort signatureScheme) => new RsaTlsSigningKey(key).CanSignTls12(signatureScheme);

    /// <inheritdoc />
    public byte[] Sign(ushort signatureScheme, byte[] handshakeMessages) => new RsaTlsSigningKey(key).SignTls12(signatureScheme, handshakeMessages);

    /// <inheritdoc />
    public void Dispose()
    {
        IsDisposed = true;
        key.Dispose();
    }

    private byte[] OwnCertificate()
    {
        var request = new CertificateRequest("CN=coap-client", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.RawData;
    }
}
