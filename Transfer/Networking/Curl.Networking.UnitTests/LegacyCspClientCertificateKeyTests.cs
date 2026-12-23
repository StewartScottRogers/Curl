using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using RsaTlsSigningKey = Curl.Tls.RsaTlsSigningKey;

namespace Curl.Networking;

/// <summary>
/// STD-447 (BL-6709): curl 8.23.0's Schannel build sends no client certificate whose key a legacy CSP holds, though the
/// certificate is named by <c>--cert</c> (measured against <c>openssl s_server -verify 1</c> with an EFS and a client
/// authentication certificate in each kind of key storage); the hand-built route followed the same rule here.
/// </summary>
[TestClass]
public sealed class LegacyCspClientCertificateKeyTests
{
    [TestMethod]
    [DataRow("Microsoft Enhanced Cryptographic Provider v1.0", true)]
    [DataRow("Microsoft Enhanced RSA and AES Cryptographic Provider", true)]
    [DataRow("Microsoft Base Cryptographic Provider v1.0", true)]
    [DataRow("microsoft strong cryptographic provider", true)]
    [DataRow("Microsoft Software Key Storage Provider", false)]
    [DataRow("Microsoft Smart Card Key Storage Provider", false)]
    [DataRow("Microsoft Platform Crypto Provider", false)]
    public void IsLegacyCspProvider_ByProviderName_TellsACspFromACngProvider(string provider, bool expected) =>
        Assert.AreEqual(expected, LegacyCspClientCertificateKey.IsLegacyCspProvider(provider));

    [TestMethod]
    public void KeyIsHeldByLegacyCsp_NoCertificate_IsFalse() =>
        Assert.IsFalse(LegacyCspClientCertificateKey.KeyIsHeldByLegacyCsp(null));

    [TestMethod]
    public void KeyIsHeldByLegacyCsp_ACertificateWithAnEcdsaKey_IsFalse()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        Assert.IsFalse(LegacyCspClientCertificateKey.KeyIsHeldByLegacyCsp(certificate));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [SupportedOSPlatform("windows")]
    public void KeyIsHeldByLegacyCsp_ACertificateWithACngKey_IsFalse()
    {
        using var key = new RSACng(2048);
        var request = new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        Assert.IsFalse(LegacyCspClientCertificateKey.KeyIsHeldByLegacyCsp(certificate));
    }

    [TestMethod]
    public void KeyIsHeldByLegacyCsp_ACertificateWithAHandBuiltKey_IsFalse()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var handBuilt = new HandBuiltKeyCertificate(certificate, [], new RsaTlsSigningKey(key));

        Assert.IsFalse(LegacyCspClientCertificateKey.KeyIsHeldByLegacyCsp(handBuilt));
    }
    [TestMethod]
    [DataRow(true, true, false)]
    [DataRow(true, false, true)]
    [DataRow(false, true, true)]
    public void PresentedBy_ByBuildAndKeyStorage_SendsTheCertificateExceptSchannelsLegacyCspKey(bool matchesSchannelBuild, bool keyIsHeldByLegacyCsp, bool expectedPresented)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var provider = new HandBuiltTlsProvider(new TlsClientOptions(), matchesSchannelBuild, TimeProvider.System, new Curl.Networking.Fakes.FakeClientCertificateStore(), Curl.Tls.SystemTlsRandomSource.Instance)
        {
            KeyIsHeldByLegacyCsp = _ => keyIsHeldByLegacyCsp,
        };

        Assert.AreEqual(expectedPresented, provider.PresentedBy(certificate) is not null);
    }
}
