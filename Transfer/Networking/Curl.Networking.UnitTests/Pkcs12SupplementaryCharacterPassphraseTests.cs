using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// BL-7374: a PKCS#12 passphrase with a character outside the basic multilingual plane, here U+1F511 between k and y.
/// Measured with a file .NET wrote: curl 8.24.0 with OpenSSL and the <c>curl.exe</c> of Windows use it; curl 8.24.0 with
/// LibreSSL does not.
/// </summary>
[TestClass]
public sealed class Pkcs12SupplementaryCharacterPassphraseTests
{
    private const string Passphrase = "k\U0001F511y";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-supplementary-passphrase-" + Guid.NewGuid().ToString("N"));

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
    [DataRow("Schannel")]
    public void TheFile_IsLoadedWhereTheBuildsCurlUsesIt(string libraryName)
    {
        var (loaded, failure) = Load(Enum.Parse<ClientCertificateLibrary>(libraryName));

        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            Assert.IsTrue(loaded!.HasPrivateKey);
        }
    }

    [TestMethod]
    public void TheFile_IsRefusedAsLibreSslDoes()
    {
        var (loaded, failure) = Load(ClientCertificateLibrary.LibreSsl);

        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure?.ExitCode);
    }

    private (X509Certificate2? Certificate, ConnectResult? Failure) Load(ClientCertificateLibrary library)
    {
        using var key = RSA.Create(2048);
        using var certificate = new CertificateRequest("CN=client", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "client.p12");
        File.WriteAllBytes(path, certificate.ExportPkcs12(Pkcs12ExportPbeParameters.Pbes2Aes256Sha256, Passphrase));

        var result = library == ClientCertificateLibrary.Schannel
            ? ClientCertificateLoader.LoadAsSchannelBuild(path, Passphrase, null, new Fakes.FakeClientCertificateStore())
            : ClientCertificateLoader.LoadAsOpenSslBuild(path, Passphrase, null, "P12", null, library: library);

        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("library", library);
        diagnostics.Act("failure", result.Failure?.ErrorMessage);
        diagnostics.Assert("exit code", "as curl 8.24.0", result.Failure?.ExitCode);
        return result;
    }
}
