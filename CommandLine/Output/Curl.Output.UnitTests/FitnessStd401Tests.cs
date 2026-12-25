using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// STD-401 (BL-6633): curl 8.23.0's OpenSSL build prints <c>OpenSSL verify result: &lt;hex&gt;</c> after a
/// refused certificate's details (exit 60), and the negotiated group and signature in the connection line.
/// It prints neither the verdict line nor the pin's hash for a refused certificate.
/// </summary>
[TestClass]
public sealed class FitnessStd401Tests
{
    [TestMethod]
    public void TlsHandshake_OpenSslRefusedCertificate_PrintsTheVerifyResultInHexAndNoVerdict()
    {
        using var certificate = SelfSigned();

        string[] lines = [.. TransferEventInfoText.TlsHandshake(Refused(certificate, 20), TlsBackend.OpenSsl)];

        Assert.AreEqual("SSL connection using TLSv1.3 / TLS_AES_256_GCM_SHA384 / X25519MLKEM768 / RSASSA-PSS", lines[0]);
        Assert.AreEqual("  subjectAltName: \"localhost\" matches cert's \"localhost\"", lines[^2]);
        Assert.AreEqual("OpenSSL verify result: 14", lines[^1]);
        Assert.IsFalse(lines.Any(line => line.Contains("[blank]", StringComparison.Ordinal) || line.Contains("verified via", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TlsHandshake_OpenSslRefusedCertificateWithAPin_PrintsNoPinHash()
    {
        using var certificate = SelfSigned();

        string[] lines = [.. TransferEventInfoText.TlsHandshake(Refused(certificate, 10) with { PinnedPublicKeyHash = "sha256//x" }, TlsBackend.OpenSsl)];

        Assert.AreEqual("OpenSSL verify result: a", lines[^1]);
    }

    [TestMethod]
    public void TlsHandshake_LibreSslRefusedCertificate_PrintsTheVerifyResultInHexAndNoVerdict()
    {
        using var certificate = SelfSigned();

        string[] lines = [.. TransferEventInfoText.TlsHandshake(Refused(certificate, 20) with { IsQuic = true }, TlsBackend.Schannel)];

        Assert.AreEqual("  subjectAltName: \"localhost\" matches cert's \"localhost\"", lines[^2]);
        Assert.AreEqual("OpenSSL verify result: 14", lines[^1]);
    }

    private static TlsHandshakeEvent Refused(X509Certificate2 certificate, long verifyResult) => new()
    {
        ProtocolVersion = SslProtocols.Tls13,
        CipherSuite = System.Net.Security.TlsCipherSuite.TLS_AES_256_GCM_SHA384,
        NegotiatedGroupName = "X25519MLKEM768",
        PeerSignatureTypeName = "RSASSA-PSS",
        NegotiatedApplicationProtocol = null,
        OfferedApplicationProtocols = [],
        ServerCertificate = certificate,
        CertificateVerified = false,
        CertificateVerifyResult = verifyResult,
        PeerCertificateChain = [certificate],
        VerifiedHostName = "localhost",
        Failed = true,
    };

    private static X509Certificate2 SelfSigned()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        return request.CreateSelfSigned(new DateTimeOffset(2026, 9, 28, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 9, 28, 0, 0, 0, TimeSpan.Zero));
    }
}
