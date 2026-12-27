using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// BL-7375: the <c>curl.exe</c> of Windows loads a PKCS#12 file whose EC key asks for the local machine key set, as
/// <c>openssl pkcs12 -LMK</c> writes it, without administrator rights.
/// </summary>
[TestClass]
public sealed class Pkcs12LocalMachineKeySetTests
{
    private const string Passphrase = "secret";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-machine-key-set-" + Guid.NewGuid().ToString("N"));

    public TestContext TestContext { get; set; } = null!;

    [TestCleanup]
    public void DeleteFiles()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    public void LoadAsSchannelBuild_EcKeyThatAsksForTheLocalMachineKeySet_LoadsTheCertificateWithItsKey()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var certificate = new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "client.p12");
        File.WriteAllBytes(path, WithMac(Passphrase, Safe(CertificateBag(certificate)), Safe(LocalMachineKeyBag(key.ExportPkcs8PrivateKey()))));

        var (loaded, failure) = ClientCertificateLoader.LoadAsSchannelBuild(path, Passphrase, null, new Fakes.FakeClientCertificateStore());

        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("key", "EC P-256 with the local machine key set attribute");
        diagnostics.Act("failure", failure?.ErrorMessage);
        diagnostics.Assert("has its private key", true, loaded?.HasPrivateKey);
        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            using var loadedKey = loaded!.GetECDsaPrivateKey();
            Assert.IsNotNull(loadedKey);
            Assert.IsNotEmpty(loadedKey.SignData([1, 2, 3], HashAlgorithmName.SHA256));
        }
    }
}
