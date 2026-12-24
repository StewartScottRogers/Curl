using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7305, measured with curl 8.24.0 against <c>openssl s_server -Verify 3</c>, TLS 1.2 and 1.3 alike: a <c>--cert-type P12</c>
/// file without a key or a certificate is exit 58, and so is one under RC2 or another scheme of OpenSSL's legacy provider in the
/// OpenSSL build, once the passphrase is right. curl's LibreSSL build reads the legacy schemes.
/// </summary>
[TestClass]
public sealed class Pkcs12UnusableFileTests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string RsaPss = HandBuiltPrivateKeyReader.RsaSsaPssOid;

    private const string CertificateMissing =
        "could not load PKCS12 client certificate, OpenSSL error error:0A0C0102:SSL routines::passed a null parameter";

    private const string EncryptionUnsupported =
        "could not parse PKCS12 file, check password, OpenSSL error error:0308010C:digital envelope routines::unsupported";

    private const string PassphraseBad =
        "could not parse PKCS12 file, check password, OpenSSL error error:11800071:PKCS12 routines::mac verify failure";

    // Written for this test by OpenSSL 3.5.9: openssl pkcs12 -export -legacy, the certificate under 40-bit RC2 and the 1024-bit RSA key
    // under triple DES. The passphrase is secret.
    private const string OpenSslLegacyFileOfAnRsaKey = """
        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
        """;

    // The same with a 1024-bit id-RSASSA-PSS key.
    private const string OpenSslLegacyFileOfAnRsaPssKey = """
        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
        """;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Rsa, ClientCertificateLibrary.OpenSsl)]
    [DataRow(RsaPss, ClientCertificateLibrary.OpenSsl)]
    [DataRow(Rsa, ClientCertificateLibrary.LibreSsl)]
    [DataRow(RsaPss, ClientCertificateLibrary.LibreSsl)]
    public void WithoutAKey_IsExit58(string keyAlgorithm, object library)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(keyAlgorithm, key.ExportRSAPublicKey());

        AssertFailed(CertificateMissing, FileOf(Safe(CertificateBag(certificate))), null, (ClientCertificateLibrary)library);
    }

    [TestMethod]
    [DataRow(Rsa, ClientCertificateLibrary.OpenSsl)]
    [DataRow(RsaPss, ClientCertificateLibrary.OpenSsl)]
    [DataRow(Rsa, ClientCertificateLibrary.LibreSsl)]
    [DataRow(RsaPss, ClientCertificateLibrary.LibreSsl)]
    public void WithoutACertificate_IsExit58(string keyAlgorithm, object library)
    {
        using var key = RSA.Create(2048);

        AssertFailed(CertificateMissing, FileOf(Safe(KeyBag(PrivateKeyInfo(keyAlgorithm, key)))), null, (ClientCertificateLibrary)library);
    }

    [TestMethod]
    [DataRow(Rsa)]
    [DataRow(RsaPss)]
    public void WithAKeyOfAnotherCertificate_IsExit58(string keyAlgorithm)
    {
        using var key = RSA.Create(2048);
        using var otherKey = RSA.Create(2048);
        using var certificate = CertificateFor(keyAlgorithm, otherKey.ExportRSAPublicKey());

        AssertFailed(CertificateMissing, FileOf(Safe(CertificateBag(certificate), KeyBag(PrivateKeyInfo(keyAlgorithm, key)))), null);
    }

    [TestMethod]
    [DataRow(Rsa, "secret", EncryptionUnsupported)]
    [DataRow(RsaPss, "secret", EncryptionUnsupported)]
    [DataRow(Rsa, "wrong", PassphraseBad)]
    [DataRow(RsaPss, "wrong", PassphraseBad)]
    [DataRow(Rsa, null, PassphraseBad)]
    public void OnOpenSsl_AFileUnderRc2_IsExit58OnceThePassphraseIsRight(string keyAlgorithm, string? passphrase, string message) =>
        AssertFailed(message, Convert.FromBase64String(keyAlgorithm == Rsa ? OpenSslLegacyFileOfAnRsaKey : OpenSslLegacyFileOfAnRsaPssKey), passphrase);

    // Only an RSA key: the hand-built reader of an id-RSASSA-PSS key has no RC2.
    [TestMethod]
    [DataRow(ClientCertificateLibrary.LibreSsl)]
    [DataRow(ClientCertificateLibrary.Schannel)]
    public void OnTheOtherLibraries_AFileUnderRc2_IsLoaded(object library)
    {
        var (loaded, failure) = Load(Convert.FromBase64String(OpenSslLegacyFileOfAnRsaKey), "secret", (ClientCertificateLibrary)library);

        using (loaded)
        {
            Assert.IsNull(failure, failure?.ErrorMessage);
            Assert.IsTrue(loaded!.HasPrivateKey);
        }
    }

    [TestMethod]
    [DataRow("1.2.840.113549.1.5.3")]
    [DataRow("1.2.840.113549.1.5.6")]
    [DataRow("1.2.840.113549.1.5.10")]
    [DataRow("1.2.840.113549.1.5.11")]
    [DataRow("1.2.840.113549.1.12.1.1")]
    [DataRow("1.2.840.113549.1.12.1.2")]
    [DataRow("1.2.840.113549.1.12.1.5")]
    [DataRow("1.2.840.113549.1.12.1.6")]
    public void OnOpenSsl_ACertificateOrKeyUnderALegacyScheme_IsExit58(string scheme) =>
        AssertUnsupportedInEitherPlace(PasswordScheme(scheme));

    [TestMethod]
    [DataRow("1.3.14.3.2.7")]
    [DataRow("1.2.840.113549.3.2")]
    [DataRow("1.3.6.1.4.1.3029.1.2")]
    [DataRow("1.2.840.113533.7.66.10")]
    [DataRow("1.3.6.1.4.1.188.7.1.1.2")]
    [DataRow("1.2.410.200004.1.4")]
    public void OnOpenSsl_ACertificateOrKeyUnderPbes2WithALegacyCipher_IsExit58(string cipher) =>
        AssertUnsupportedInEitherPlace(Pbes2(cipher));

    [TestMethod]
    [DataRow("1.2.840.113549.1.12.1.3", null)]
    [DataRow("1.2.840.113549.1.12.1.4", null)]
    [DataRow(null, "1.2.840.113549.3.7")]
    [DataRow(null, "2.16.840.1.101.3.4.1.42")]
    public void ASchemeOfTheDefaultProvider_IsNoLegacyOne(string? scheme, string? cipher)
    {
        var algorithm = scheme is null ? Pbes2(cipher!) : PasswordScheme(scheme);

        Assert.IsFalse(Pkcs12EncryptionSchemes.IncludeOneOpenSslRefuses(FileOf(UnopenableSafe(algorithm), Safe(UnopenableKeyBag(algorithm)))));
    }

    // OpenSSL decrypts the first key alone, so the scheme of a second one does not matter.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ASecondKeyUnderALegacyScheme_DoesNotMatter(bool inTheSameSafe)
    {
        using var key = RSA.Create(2048);
        var first = KeyBag(PrivateKeyInfo(Rsa, key));
        var second = UnopenableKeyBag(PasswordScheme("1.2.840.113549.1.12.1.6"));

        Assert.IsFalse(Pkcs12EncryptionSchemes.IncludeOneOpenSslRefuses(inTheSameSafe ? FileOf(Safe(first, second)) : FileOf(Safe(first), Safe(second))));
    }

    [TestMethod]
    public void AMalformedOrSignedFile_NamesNoLegacyScheme()
    {
        Assert.IsFalse(Pkcs12EncryptionSchemes.IncludeOneOpenSslRefuses([0x30, 0x01]));
        Assert.IsFalse(Pkcs12EncryptionSchemes.IncludeOneOpenSslRefuses(Sequence(Encode(writer => writer.WriteInteger(3)), TypedValue("1.2.840.113549.1.7.2", OctetString([])))));
    }

    private void AssertUnsupportedInEitherPlace(byte[] algorithm)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());

        AssertFailed(EncryptionUnsupported, FileOf(UnopenableSafe(algorithm), Safe(KeyBag(PrivateKeyInfo(Rsa, key)))), null);
        AssertFailed(EncryptionUnsupported, FileOf(Safe(CertificateBag(certificate), UnopenableKeyBag(algorithm))), null);
    }

    private void AssertFailed(string message, byte[] contents, string? passphrase, ClientCertificateLibrary library = ClientCertificateLibrary.OpenSsl)
    {
        var (loaded, failure) = Load(contents, passphrase, library);

        Diagnostics.Assert("message", message, failure?.ErrorMessage);
        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure!.ExitCode);
        Assert.AreEqual(message, failure.ErrorMessage);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(byte[] contents, string? passphrase, ClientCertificateLibrary library) =>
        ClientCertificateLoader.LoadAsOpenSslBuild(
            new TlsClientOptions(ClientCertificateBlob: contents, CertificateType: "P12", Passphrase: passphrase), securityLevel: 0, library);

    // AlgorithmIdentifier of a scheme whose parameters are a salt and an iteration count.
    private static byte[] PasswordScheme(string oid) =>
        Sequence(ObjectIdentifier(oid), Sequence(OctetString(new byte[8]), Encode(writer => writer.WriteInteger(1))));

    private static byte[] Pbes2(string cipherOid)
    {
        var derivation = Sequence(ObjectIdentifier("1.2.840.113549.1.5.12"), Sequence(OctetString(new byte[8]), Encode(writer => writer.WriteInteger(1))));
        return Sequence(ObjectIdentifier("1.2.840.113549.1.5.13"), Sequence(derivation, Sequence(ObjectIdentifier(cipherOid), OctetString(new byte[8]))));
    }
}
