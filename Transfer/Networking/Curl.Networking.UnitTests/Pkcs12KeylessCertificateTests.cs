using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7372: a PKCS#12 file whose certificate has no private key in it. The <c>curl.exe</c> of Windows (8.23.0, Schannel) refuses a
/// certificate alone, the key of another certificate and a key inside a nested SafeContents bag; curl 8.24.0 with OpenSSL and with
/// LibreSSL uses the nested key and refuses the other two.
/// </summary>
[TestClass]
public sealed class Pkcs12KeylessCertificateTests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string SafeContentsBagOid = "1.2.840.113549.1.12.10.1.6";

    private const string Passphrase = "secret";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-keyless-certificate-" + Guid.NewGuid().ToString("N"));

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
    [DataRow("certificate alone")]
    [DataRow("key of another certificate")]
    [DataRow("nested key")]
    [DataRow("nested certificate and key")]
    [DataRow("doubly nested key")]
    public void LoadAsSchannelBuild_NoKeyForTheCertificate_IsExit58(string content)
    {
        var path = WriteFile(content);

        var (loaded, failure) = ClientCertificateLoader.LoadAsSchannelBuild(path, Passphrase, null, new Fakes.FakeClientCertificateStore());

        Report(content, failure);
        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure?.ExitCode);
        Assert.AreEqual($"schannel: Failed to get certificate from file {path}, last error is 0x80092004", failure?.ErrorMessage);
    }

    [TestMethod]
    [DataRow("nested key", "OpenSsl")]
    [DataRow("nested key", "LibreSsl")]
    [DataRow("nested certificate and key", "OpenSsl")]
    [DataRow("nested certificate and key", "LibreSsl")]
    [DataRow("doubly nested key", "OpenSsl")]
    [DataRow("key after a nested certificate", "OpenSsl")]
    public void LoadAsOpenSslBuild_ANestedKey_IsUsed(string content, string libraryName)
    {
        var path = WriteFile(content);

        var (loaded, failure) = ClientCertificateLoader.LoadAsOpenSslBuild(path, Passphrase, null, "P12", null, library: Enum.Parse<ClientCertificateLibrary>(libraryName));

        Report(content, failure);
        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            Assert.IsTrue(loaded!.HasPrivateKey);
        }
    }

    private void Report(string content, ConnectResult? failure)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("content", content);
        diagnostics.Act("failure", failure?.ErrorMessage);
        diagnostics.Assert("exit code", "as curl", failure?.ExitCode);
    }

    private string WriteFile(string content)
    {
        using var key = RSA.Create(2048);
        using var other = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        var certificateBag = CertificateBag(certificate);
        var keyBag = KeyBag(PrivateKeyInfo(Rsa, key));
        byte[][] bags = content switch
        {
            "certificate alone" => [certificateBag],
            "key of another certificate" => [certificateBag, KeyBag(PrivateKeyInfo(Rsa, other))],
            "nested key" => [certificateBag, TypedValue(SafeContentsBagOid, Sequence(keyBag))],
            "doubly nested key" => [certificateBag, TypedValue(SafeContentsBagOid, Sequence(TypedValue(SafeContentsBagOid, Sequence(keyBag))))],
            "key after a nested certificate" => [TypedValue(SafeContentsBagOid, Sequence(certificateBag)), keyBag],
            _ => [TypedValue(SafeContentsBagOid, Sequence(certificateBag, keyBag))],
        };
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "client.p12");
        File.WriteAllBytes(path, WithMac(Passphrase, Safe(bags)));
        return path;
    }
}
