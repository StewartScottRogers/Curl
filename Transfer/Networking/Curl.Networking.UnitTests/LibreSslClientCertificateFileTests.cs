using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// BL-7367: what curl 8.24.0 for Windows (LibreSSL 4.4.1) says over HTTP/3 of a <c>--cert</c> or <c>--key</c> it cannot use.
/// </summary>
[TestClass]
public sealed class LibreSslClientCertificateFileTests
{
    private const string Suffix = ", (no key found, wrong passphrase, or wrong file format?)";

    private const string NoSuchFile = "error:02FFF002:system library:func(4095):No such file or directory";

    private const string Denied = "error:02FFF00D:system library:func(4095):Permission denied";

    private const string Asn1 = ":asn1 encoding routines:CRYPTO_internal:";

    private const string Pem = ":PEM routines:CRYPTO_internal:";

    private const string Certificate = "-----BEGIN CERTIFICATE-----\n";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-libressl-cert-file-" + Guid.NewGuid().ToString("N"));

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void CreateDirectory() => Directory.CreateDirectory(_directory);

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("PEM", "PEM", NoSuchFile)]
    [DataRow("DER", "ASN1", NoSuchFile)]
    public void AMissingCertificateFile_IsNamedAsLibreSslDoes(string type, string name, string error) =>
        AssertNotLoaded(Path.Combine(_directory, "missing"), type, name, error);

    [TestMethod]
    [DataRow("PEM", "PEM", Denied)]
    [DataRow("DER", "ASN1", Denied)]
    public void ADirectory_IsDeniedAsLibreSslDoes(string type, string name, string error) => AssertNotLoaded(_directory, type, name, error);

    [TestMethod]
    [DataRow("", "error:09FFF06C" + Pem + "no start line")]
    [DataRow(Certificate + "abc\n", "error:09FFF066" + Pem + "bad end line")]
    [DataRow(Certificate + "!!!!\n-----END CERTIFICATE-----\n", "error:09FFF064" + Pem + "bad base64 decode")]
    [DataRow(Certificate + "MAMCAQU=\n-----END CERTIFICATE-----\n", "error:0DFFF0A8" + Asn1 + "wrong tag")]
    public void APemFileThatDoesNotLoad_IsNamedAsLibreSslDoes(string text, string error)
    {
        var path = Path.Combine(_directory, "client.pem");
        File.WriteAllText(path, text);

        AssertNotLoaded(path, "PEM", "PEM", error);
    }

    [TestMethod]
    [DataRow("", "error:0DFFF07B" + Asn1 + "header too long")]
    [DataRow("junk", "error:0DFFF08E" + Asn1 + "not enough data")]
    public void ADerFileThatDoesNotLoad_IsNamedAsLibreSslDoes(string text, string error)
    {
        var path = Path.Combine(_directory, "client.der");
        File.WriteAllText(path, text);

        AssertNotLoaded(path, "DER", "ASN1", error);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMissingOrUnreadablePkcs12File_IsNotOpened(bool isDirectory)
    {
        var path = isDirectory ? _directory : Path.Combine(_directory, "missing");

        AssertFailure(path, "P12", $"could not open PKCS12 file '{path}'");
    }

    [TestMethod]
    [DataRow("ENG", "SSL_FILETYPE_ENGINE not supported for certificate")]
    [DataRow("PROV", "SSL_FILETYPE_PROVIDER not supported for certificate")]
    public void ACertificateTypeThatNamesNoFile_IsNotSupported(string type, string message) => AssertFailure("pkcs11:object", type, message);

    [TestMethod]
    [DataRow("ENG", "SSL_FILETYPE_ENGINE not supported for private key")]
    [DataRow("PROV", "SSL_FILETYPE_PROVIDER not supported for private key")]
    public void AKeyTypeThatNamesNoFile_IsNotSupported(string keyType, string message)
    {
        var path = Path.Combine(_directory, "client.pem");
        File.WriteAllText(path, Certificate + Convert.ToBase64String(CertificateDer()) + "\n-----END CERTIFICATE-----\n");

        var (_, failure) = ClientCertificateLoader.LoadAsOpenSslBuild(path, null, "pkcs11:key", "PEM", keyType, library: ClientCertificateLibrary.LibreSsl);

        Report(message, failure);
    }

    private static byte[] CertificateDer()
    {
        using var key = System.Security.Cryptography.RSA.Create(2048);
        using var certificate = Pkcs12FileBuilder.CertificateFor("1.2.840.113549.1.1.1", key.ExportRSAPublicKey());
        return certificate.RawData;
    }

    private void AssertNotLoaded(string path, string type, string name, string error) =>
        AssertFailure(path, type, $"could not load {name} client certificate from {path}, LibreSSL error {error}{Suffix}");

    private void AssertFailure(string path, string type, string message)
    {
        var (loaded, failure) = ClientCertificateLoader.LoadAsOpenSslBuild(path, null, null, type, null, library: ClientCertificateLibrary.LibreSsl);

        Assert.IsNull(loaded);
        Report(message, failure);
    }

    private void Report(string message, ConnectResult? failure)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Act("failure", failure?.ErrorMessage);
        diagnostics.Assert("message", message, failure?.ErrorMessage);
        Assert.AreEqual(message, failure?.ErrorMessage);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure?.ExitCode);
    }
}
