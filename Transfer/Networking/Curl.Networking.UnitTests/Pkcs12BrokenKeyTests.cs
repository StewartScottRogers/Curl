using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Cryptography;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7352: a <c>--cert-type P12</c> file whose MAC is right and whose private key is broken is exit 58, as it is with curl 8.24.0, and
/// never reaches Windows' own import, which ends the process for some keys that do not decrypt (ADR-1933).
/// </summary>
[TestClass]
public sealed class Pkcs12BrokenKeyTests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string Passphrase = "secret";

    private const string Aes256Cbc = "2.16.840.1.101.3.4.1.42";

    private const string Camellia256Cbc = "1.2.392.200011.61.1.1.1.4";

    private static readonly byte[] Salt = [1, 2, 3, 4, 5, 6, 7, 8];

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "curl-broken-key-" + Guid.NewGuid().ToString("N"));

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestCleanup]
    public void DeleteFiles()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("0000000000000000000000000000000000")]
    [DataRow("00000000000000000000000000000000")]
    [DataRow("0000000000000000000000000000000000000000000000000000000000000000")]
    [DataRow("5BA6C10F7E92D4388316F0A97C2BE45D")]
    public void AKeyThatDoesNotDecrypt_IsExit58OnEveryLibrary(string ciphertext)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());

        AssertExit58OnEveryLibrary(certificate, EncryptedKeyBag(Pbes2(Aes256Cbc), Convert.FromHexString(ciphertext)));
    }

    [TestMethod]
    public void AKeyOf1232RandomBytes_IsExit58OnEveryLibrary()
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        byte[] ciphertext = new byte[1232];
        new Random(7352).NextBytes(ciphertext);

        AssertExit58OnEveryLibrary(certificate, EncryptedKeyBag(Pbes2(Aes256Cbc), ciphertext));
    }

    [TestMethod]
    [DataRow("1.2.840.113549.1.12.1.3", 0)]
    [DataRow("1.2.840.113549.1.12.1.3", 8)]
    [DataRow("1.2.840.113549.1.12.1.3", 9)]
    [DataRow("1.2.840.113549.1.12.1.6", 0)]
    [DataRow("1.2.840.113549.1.12.1.6", 9)]
    [DataRow("1.2.840.113549.1.12.1.1", 8)]
    public void AKeyUnderAnOlderSchemeThatDoesNotDecrypt_IsExit58OnEveryLibrary(string scheme, int length)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());

        AssertExit58OnEveryLibrary(certificate, EncryptedKeyBag(PasswordScheme(scheme), new byte[length]));
    }

    // What decrypts is still no key: nothing, an empty sequence, a version alone, a key without its octets, and one whose algorithm is a number.
    [TestMethod]
    [DataRow("")]
    [DataRow("3000")]
    [DataRow("3003020100")]
    [DataRow("3012020100300D06092A864886F70D0101010500")]
    [DataRow("30080201003003020100")]
    public void AContentThatIsNoPrivateKey_IsExit58OnEveryLibrary(string content)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        byte[] plain = Convert.FromHexString(content);

        AssertExit58OnEveryLibrary(certificate, EncryptedKeyBag(Pbes2(Aes256Cbc), EncryptWithAes(plain)));
        if (plain.Length != 0)
        {
            AssertExit58OnEveryLibrary(certificate, KeyBag(plain));
        }
    }

    // Windows' own import leaves out a key it cannot use when it does not end the process; OpenSSL and LibreSSL read the first key alone.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void InTheSchannelBuild_AKeyThatDoesNotDecryptBesideOneThatDoes_IsLeftOut(bool isFirst)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        byte[] broken = EncryptedKeyBag(Pbes2(Aes256Cbc), new byte[16]);
        byte[] usable = EncryptedKeyBag(Pbes2(Aes256Cbc), EncryptWithAes(key.ExportPkcs8PrivateKey()));

        AssertLoaded(certificate, LoadInTheSchannelBuild(WithMac(Passphrase, Safe(CertificateBag(certificate)), isFirst ? Safe(broken, usable) : Safe(usable, broken)), Passphrase));
    }

    [TestMethod]
    public void InTheSchannelBuild_EveryKeyOfAFileIsRead()
    {
        using var firstKey = RSA.Create(2048);
        using var lastKey = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, lastKey.ExportRSAPublicKey());

        AssertLoaded(certificate, LoadInTheSchannelBuild(
            WithMac(Passphrase, Safe(CertificateBag(certificate)), Safe(KeyBag(firstKey.ExportPkcs8PrivateKey()), EncryptedKeyBag(Pbes2(Aes256Cbc), EncryptWithAes(lastKey.ExportPkcs8PrivateKey())))),
            Passphrase));
    }

    // Windows' own import takes it, and Curl then has no certificate to send; the curl.exe of Windows refuses it (measured, BL-7352).
    [TestMethod]
    public void InTheSchannelBuild_AFileWithoutAKey_IsLoadedWithoutOne()
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());

        var (loaded, failure) = LoadInTheSchannelBuild(WithMac(Passphrase, Safe(CertificateBag(certificate))), Passphrase);

        using (loaded)
        {
            Assert.IsNull(failure, failure?.ErrorMessage);
            Assert.IsFalse(loaded!.HasPrivateKey);
        }
    }

    [TestMethod]
    public void InTheSchannelBuild_ACipherWindowsDoesNotHave_IsExit58AsBefore()
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());

        var (loaded, failure) = LoadInTheSchannelBuild(WithMac(Passphrase, Safe(CertificateBag(certificate)), Safe(UnopenableKeyBag(Pbes2(Camellia256Cbc)))), Passphrase);

        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure!.ExitCode);
        Assert.AreEqual($"schannel: Failed to import cert file {FilePath}, password is bad", failure.ErrorMessage);
    }

    // PKCS#12's own schemes take an empty passphrase for a terminating null character in some tools' files and for nothing in others'.
    [TestMethod]
    [DataRow("1.2.840.113549.1.12.1.3", "")]
    [DataRow("1.2.840.113549.1.12.1.3", null)]
    [DataRow("1.2.840.113549.1.12.1.5", "")]
    [DataRow("1.2.840.113549.1.12.1.5", null)]
    public void AKeyUnderAnEmptyPassphrase_IsReadHoweverItIsWritten(string scheme, string? password)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        byte[] keyBag = EncryptedKeyBag(PasswordScheme(scheme), EncryptWithPkcs12Scheme(scheme, password, key.ExportPkcs8PrivateKey()));
        byte[] contents = WithMac(string.Empty, Safe(CertificateBag(certificate)), Safe(keyBag));

        AssertLoaded(certificate, LoadInTheSchannelBuild(contents, null));
        AssertLoaded(certificate, LoadBlob(contents, null, ClientCertificateLibrary.LibreSsl));
    }

    [TestMethod]
    [DynamicData(nameof(OpenSslEncryptedKeys.OfLegacyProvider), typeof(OpenSslEncryptedKeys))]
    public void AKeyUnderAPassphrase_IsNotDecryptedWithAnEmptyOne(string scheme, string key)
    {
        Diagnostics.Arrange("scheme", scheme);
        string decrypted;
        try
        {
            decrypted = Convert.ToHexString(EncryptedPrivateKeyInfoDecryption.Decrypt(Convert.FromBase64String(key), string.Empty, withLegacySchemes: true));
        }
        catch (CryptographicException)
        {
            decrypted = string.Empty;
        }

        Assert.AreNotEqual(OpenSslEncryptedKeys.PrivateKeyInfo, decrypted);
    }

    private string FilePath => Path.Combine(_directory, "client.p12");

    private void AssertExit58OnEveryLibrary(X509Certificate2 certificate, byte[] keyBag)
    {
        byte[] contents = WithMac(Passphrase, Safe(CertificateBag(certificate)), Safe(keyBag));

        AssertExit58("the Schannel build", LoadInTheSchannelBuild(contents, Passphrase), $"schannel: Failed to get certificate from file {FilePath}, last error is 0x80092004");
        foreach (var library in Enum.GetValues<ClientCertificateLibrary>())
        {
            AssertExit58(library.ToString(), LoadBlob(contents, Passphrase, library), null);
        }
    }

    private void AssertExit58(string reader, (X509Certificate2? Certificate, ConnectResult? Failure) result, string? message)
    {
        Diagnostics.Act(reader, result.Failure?.ErrorMessage);
        Assert.IsNull(result.Certificate, reader);
        Assert.AreEqual(CurlExitCode.SslCertProblem, result.Failure!.ExitCode, reader);
        Assert.AreEqual(message ?? result.Failure.ErrorMessage, result.Failure.ErrorMessage);
    }

    private static void AssertLoaded(X509Certificate2 expected, (X509Certificate2? Certificate, ConnectResult? Failure) result)
    {
        using (result.Certificate)
        {
            Assert.IsNull(result.Failure, result.Failure?.ErrorMessage);
            Assert.IsTrue(result.Certificate!.HasPrivateKey);
            CollectionAssert.AreEqual(expected.RawData, result.Certificate.RawData);
        }
    }

    private (X509Certificate2? Certificate, ConnectResult? Failure) LoadInTheSchannelBuild(byte[] contents, string? passphrase)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllBytes(FilePath, contents);
        return ClientCertificateLoader.LoadAsSchannelBuild(FilePath, passphrase, "P12", new FakeClientCertificateStore());
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadBlob(byte[] contents, string? passphrase, ClientCertificateLibrary library) =>
        ClientCertificateLoader.LoadAsOpenSslBuild(new TlsClientOptions(ClientCertificateBlob: contents, CertificateType: "P12", Passphrase: passphrase), securityLevel: 0, library);

    // PBES2 with PBKDF2, HMAC-SHA-1 and one iteration, and an initialization vector of zeros.
    private static byte[] Pbes2(string cipher) => Sequence(
        ObjectIdentifier("1.2.840.113549.1.5.13"),
        Sequence(
            Sequence(ObjectIdentifier("1.2.840.113549.1.5.12"), Sequence(OctetString(Salt), Encode(writer => writer.WriteInteger(1)))),
            Sequence(ObjectIdentifier(cipher), OctetString(new byte[16]))));

    private static byte[] EncryptWithAes(byte[] content)
    {
        using var aes = Aes.Create();
        aes.Key = Rfc2898DeriveBytes.Pbkdf2(Passphrase, Salt, 1, HashAlgorithmName.SHA1, 32);
        return aes.EncryptCbc(content, new byte[16]);
    }

    private static byte[] PasswordScheme(string oid) => Sequence(ObjectIdentifier(oid), Sequence(OctetString(Salt), Encode(writer => writer.WriteInteger(1))));

    // Three-key triple DES or 128-bit RC2.
    private static byte[] EncryptWithPkcs12Scheme(string scheme, string? password, byte[] content)
    {
        using SymmetricAlgorithm cipher = scheme.EndsWith(".3", StringComparison.Ordinal) ? TripleDES.Create() : RC2.Create();
        byte[] key = new byte[cipher is TripleDES ? 24 : 16];
        byte[] initializationVector = new byte[8];
        Pkcs12KeyDerivation.DeriveWithSha1(password, Salt, 1, Pkcs12KeyDerivation.EncryptionKey, key);
        Pkcs12KeyDerivation.DeriveWithSha1(password, Salt, 1, Pkcs12KeyDerivation.InitializationVector, initializationVector);
        cipher.Key = key;
        return cipher.EncryptCbc(content, initializationVector);
    }
}
