using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7373: curl 8.24.0 uses a PKCS#12 file of <c>openssl pkcs12 -export -iter 400000</c>, so the MAC's iterations are not held to
/// the base class library loader's 300000.
/// </summary>
[TestClass]
public sealed class Pkcs12MacIterationTests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string Passphrase = "secret";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-mac-iterations-" + Guid.NewGuid().ToString("N"));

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
    [DataRow("OpenSsl")]
    [DataRow("LibreSsl")]
    [DataRow("Schannel")]
    public void AMacOfMoreThan300000Iterations_IsLoadedWithItsPassphraseAlone(string libraryName)
    {
        var library = Enum.Parse<ClientCertificateLibrary>(libraryName);
        var path = WriteFile();

        var (loaded, failure) = Load(library, path, Passphrase);
        var (refused, refusal) = Load(library, path, "wrong");

        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("library", library);
        diagnostics.Act("failures", (failure?.ErrorMessage, refusal?.ErrorMessage));
        diagnostics.Assert("loaded, then refused", "as curl 8.24.0", refusal?.ExitCode);
        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            Assert.IsTrue(loaded!.HasPrivateKey);
        }

        Assert.IsNull(refused);
        Assert.AreEqual(CurlExitCode.SslCertProblem, refusal?.ExitCode);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(ClientCertificateLibrary library, string path, string passphrase) =>
        library == ClientCertificateLibrary.Schannel
            ? ClientCertificateLoader.LoadAsSchannelBuild(path, passphrase, null, new Fakes.FakeClientCertificateStore())
            : ClientCertificateLoader.LoadAsOpenSslBuild(path, passphrase, null, "P12", null, library: library);

    private string WriteFile()
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "client.p12");
        File.WriteAllBytes(path, WithMac(Passphrase, 400_000, Safe(CertificateBag(certificate)), Safe(KeyBag(PrivateKeyInfo(Rsa, key)))));
        return path;
    }
}
