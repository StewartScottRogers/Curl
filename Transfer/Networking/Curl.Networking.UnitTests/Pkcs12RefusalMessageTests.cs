using System.Security.Cryptography;

using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7376: the message of exit 58 for a ciphertext in no whole blocks (curl 8.24.0 with OpenSSL) and for a cipher Windows' own
/// import does not have (the <c>curl.exe</c> of Windows, ADR-1975).
/// </summary>
[TestClass]
public sealed class Pkcs12RefusalMessageTests
{
    private const string Passphrase = "secret";

    private static readonly byte[] Salt = [1, 2, 3, 4, 5, 6, 7, 8];

    private const string Aes256Cbc = "2.16.840.1.101.3.4.1.42";

    private const string Camellia256Cbc = "1.2.392.200011.61.1.1.1.4";

    private const string TripleDesCbc = "1.2.840.113549.3.7";

    private const string Pbes1Md5Des = "1.2.840.113549.1.5.3";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-refusal-message-" + Guid.NewGuid().ToString("N"));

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
    [DataRow(0)]
    [DataRow(17)]
    public void LoadAsOpenSslBuild_ACiphertextInNoWholeBlocks_SaysWrongFinalBlockLength(int length)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor("1.2.840.113549.1.1.1", key.ExportRSAPublicKey());
        var path = WriteFile(Safe(CertificateBag(certificate)), Safe(EncryptedKeyBag(Pbes2(Aes256Cbc), new byte[length])));

        var (loaded, failure) = ClientCertificateLoader.LoadAsOpenSslBuild(path, Passphrase, null, "P12", null);

        Report(failure);
        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure?.ExitCode);
        Assert.AreEqual(
            "could not parse PKCS12 file, check password, OpenSSL error error:1C80006B:Provider routines::wrong final block length",
            failure?.ErrorMessage);
    }

    [TestMethod]
    [DataRow(Camellia256Cbc, "0x80090005")]
    [DataRow(TripleDesCbc, "0x80090005")]
    [DataRow(Pbes1Md5Des, "0x80090005")]
    public void LoadAsSchannelBuild_AKeyUnderACipherWindowsLacks_SaysFailedToImport(string cipher, string error)
    {
        var algorithm = cipher == Pbes1Md5Des ? Sequence(ObjectIdentifier(cipher), Sequence(OctetString(new byte[8]), Encode(writer => writer.WriteInteger(1)))) : Pbes2(cipher);

        AssertImportRefused(WriteFile(Safe(EncryptedKeyBag(algorithm, new byte[16]))), error);
    }

    [TestMethod]
    public void LoadAsSchannelBuild_ASafeUnderACipherWindowsLacks_SaysFailedToImportWithTheOtherError() =>
        AssertImportRefused(WriteFile(EncryptedSafe(Pbes2(Camellia256Cbc), new byte[16])), "0x80090020");

    private static byte[] Pbes2(string cipher) => Sequence(
        ObjectIdentifier("1.2.840.113549.1.5.13"),
        Sequence(
            Sequence(ObjectIdentifier("1.2.840.113549.1.5.12"), Sequence(OctetString(Salt), Encode(writer => writer.WriteInteger(1)))),
            Sequence(ObjectIdentifier(cipher), OctetString(new byte[16]))));

    private void AssertImportRefused(string path, string error)
    {
        var (loaded, failure) = ClientCertificateLoader.LoadAsSchannelBuild(path, Passphrase, null, new Fakes.FakeClientCertificateStore());

        Report(failure);
        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure?.ExitCode);
        Assert.AreEqual($"schannel: Failed to import cert file {path}, last error is {error}", failure?.ErrorMessage);
    }

    private void Report(ConnectResult? failure)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Act("failure", failure?.ErrorMessage);
        diagnostics.Assert("exit code", "as curl", failure?.ExitCode);
    }

    private string WriteFile(params byte[][] safes)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "client.p12");
        File.WriteAllBytes(path, WithMac(Passphrase, safes));
        return path;
    }
}
