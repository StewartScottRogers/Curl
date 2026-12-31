using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Cryptography;
using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7306, measured with curl 8.24.0 on OpenSSL 3.5.10 and 4.1.1 against <c>openssl s_server -Verify 3</c>, TLS 1.2 and 1.3 alike: a
/// <c>--cert-type P12</c> file whose MAC is PBMAC1 (RFC 9579) is used once the passphrase gives that MAC, and is exit 58 otherwise.
/// </summary>
[TestClass]
public sealed class Pkcs12Pbmac1Tests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string Pbkdf2Oid = "1.2.840.113549.1.5.12";

    private const string Sha1Hmac = "1.2.840.113549.2.7";

    private const string Sha256Hmac = "1.2.840.113549.2.9";

    private const string ParseFailure = "could not parse PKCS12 file, check password, OpenSSL error error:";

    private const string PassphraseBad = ParseFailure + "11800071:PKCS12 routines::mac verify failure";

    private const string NotParsed = ParseFailure + "11800072:PKCS12 routines::parse error";

    private const string NotDecrypted = ParseFailure + "1C800064:Provider routines::bad decrypt";

    private const string Unsupported = ParseFailure + "0308010C:digital envelope routines::unsupported";

    private const string NotRead = "error reading PKCS12 file '(memory blob)'";

    private static readonly byte[] Salt = [1, 2, 3, 4, 5, 6, 7, 8];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Pkcs12Pbmac1Files.ValidSha256)]
    [DataRow(Pkcs12Pbmac1Files.ValidSha256AndSha512)]
    [DataRow(Pkcs12Pbmac1Files.ValidSha512)]
    public void AValidFileOfRfc9579_IsLoadedWithItsRsaKey(string file)
    {
        var (loaded, failure) = Load(Convert.FromBase64String(file), "1234");

        using (loaded)
        {
            Assert.IsNull(failure, failure?.ErrorMessage);
            using var key = loaded!.GetRSAPrivateKey();
            Assert.IsNotNull(key);
            Assert.Contains("CN=tt", loaded!.Subject);
            using var certified = loaded.GetRSAPublicKey()!;
            CollectionAssert.AreEqual(certified.ExportParameters(false).Modulus, key.ExportParameters(false).Modulus);
            var signature = key.SignData(Salt, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            Assert.IsTrue(certified.VerifyData(Salt, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), "the private key is the certificate's");
        }
    }

    [TestMethod]
    [DataRow(Pkcs12Pbmac1Files.InvalidIterationCount, PassphraseBad)]
    [DataRow(Pkcs12Pbmac1Files.InvalidSalt, PassphraseBad)]
    [DataRow(Pkcs12Pbmac1Files.InvalidWithoutKeyLength, NotParsed)]
    public void AnInvalidFileOfRfc9579_IsExit58(string file, string message) => AssertFailed(message, Convert.FromBase64String(file), "1234");

    [TestMethod]
    public void AFileWithAnRsaPssKey_IsLoadedWithAHandBuiltKey()
    {
        var (loaded, failure) = Load(Convert.FromBase64String(Pkcs12Pbmac1Files.OfAnRsaPssKey), "secret");

        using (loaded)
        {
            Assert.IsNull(failure, failure?.ErrorMessage);
            Assert.IsInstanceOfType<HandBuiltKeyCertificate>(loaded);
            Assert.AreEqual("CN=client", loaded!.Subject);
        }
    }

    [TestMethod]
    [DataRow("wrong")]
    [DataRow("")]
    [DataRow(null)]
    public void AWrongPassphrase_IsExit58(string? passphrase)
    {
        AssertFailed(PassphraseBad, Convert.FromBase64String(Pkcs12Pbmac1Files.ValidSha256), passphrase);
        AssertFailed(PassphraseBad, Convert.FromBase64String(Pkcs12Pbmac1Files.OfAnRsaPssKey), passphrase);
    }

    // The MAC is right for the passphrase and another file's safes.
    [TestMethod]
    public void AChangedFile_IsExit58()
    {
        var mac = MacOver(ClientFile(), "secret");

        AssertFailed(PassphraseBad, WithPbmac1(ClientFile(), Pbkdf2Of(), Algorithm(Sha256Hmac), mac), "secret");
    }

    [TestMethod]
    public void AChangedMac_IsExit58()
    {
        var file = ClientFile();
        var mac = MacOver(file, "secret");
        byte[] changed = [.. mac[..^1], (byte)(mac[^1] ^ 1)];

        foreach (var value in new[] { changed, mac[..16], [], [.. mac, 0] })
        {
            AssertFailed(PassphraseBad, WithPbmac1(file, Pbkdf2Of(), Algorithm(Sha256Hmac), value), "secret");
        }
    }

    // OpenSSL takes any hash it has an HMAC with, SHA-1 and MD5 too.
    [TestMethod]
    [DataRow("1.2.840.113549.2.6", "MD5")]
    [DataRow(Sha1Hmac, "SHA1")]
    [DataRow("1.2.840.113549.2.8", "SHA224")]
    [DataRow(Sha256Hmac, "SHA256")]
    [DataRow("1.2.840.113549.2.10", "SHA384")]
    [DataRow("1.2.840.113549.2.11", "SHA512")]
    [DataRow("1.2.840.113549.2.12", "SHA512/224")]
    [DataRow("1.2.840.113549.2.13", "SHA512/256")]
    [DataRow("2.16.840.1.101.3.4.2.13", "SHA3-224")]
    [DataRow("2.16.840.1.101.3.4.2.14", "SHA3-256")]
    [DataRow("2.16.840.1.101.3.4.2.15", "SHA3-384")]
    [DataRow("2.16.840.1.101.3.4.2.16", "SHA3-512")]
    public void EveryHmacOfOpenSsl_IsTaken(string oid, string hash)
    {
        var file = ClientFile();
        var ofTheMac = WithPbmac1(file, Pbkdf2Of(), Algorithm(oid), MacOver(file, "secret", mac: hash));
        var ofTheDerivation = WithPbmac1(file, Pbkdf2Of(hmac: Algorithm(oid)), Algorithm(Sha256Hmac), MacOver(file, "secret", derivation: hash));

        AssertLoaded(ofTheMac, "secret");
        AssertLoaded(ofTheDerivation, "secret");
    }

    [TestMethod]
    [DataRow(19, false)]
    [DataRow(20, true)]
    [DataRow(64, true)]
    [DataRow(65, false)]
    [DataRow(-1, false)]
    public void AKeyLength_IsTakenFrom20To64Bytes(int keyLength, bool isTaken)
    {
        var file = ClientFile();
        var contents = WithPbmac1(file, Pbkdf2Of(keyLength: keyLength), Algorithm(Sha256Hmac), MacOver(file, "secret", keyLength: Math.Max(keyLength, 1)));

        if (isTaken)
        {
            AssertLoaded(contents, "secret");
        }
        else
        {
            AssertFailed(NotParsed, contents, "secret");
        }
    }

    // RFC 8018 appendix A.2: the pseudorandom function is HMAC-SHA-1 when none is named.
    [TestMethod]
    public void WithoutAPseudorandomFunction_TheKeyIsDerivedWithHmacSha1()
    {
        var file = ClientFile();
        var derivation = Sequence(ObjectIdentifier(Pbkdf2Oid), Sequence(OctetString(Salt), Integer(2), Integer(32)));

        AssertLoaded(WithPbmac1(file, derivation, Algorithm(Sha256Hmac), MacOver(file, "secret", derivation: "SHA1")), "secret");
    }

    // RFC 9579 section 6: PKCS#12's own derivation takes UTF-16.
    [TestMethod]
    public void ThePassphrase_IsTakenAsUtf8()
    {
        AssertLoaded(WithPbmac1Of(ClientFile("gr\u00fc\u00dfe"), "gr\u00fc\u00dfe"), "gr\u00fc\u00dfe");
    }

    [TestMethod]
    [DataRow(0, ParseFailure + "1C80007B:Provider routines::invalid iteration count")]
    [DataRow(-5, ParseFailure + "0780007D:common libcrypto routines::param unsigned integer negative value unsupported")]
    public void WithoutAnIteration_IsExit58(int iterations, string message) =>
        AssertFailed(message, WithPbmac1(ClientFile(), Pbkdf2Of(iterations: iterations), Algorithm(Sha256Hmac), new byte[32]), "secret");

    // A count PBKDF2 cannot be asked for here; curl 8.24.0 was not measured with one.
    [TestMethod]
    public void WithMoreIterationsThanAnIntHolds_IsExit58() =>
        AssertFailed(
            ParseFailure + "1C80007B:Provider routines::invalid iteration count",
            WithPbmac1(ClientFile(), Pbkdf2Of(iterations: 1L << 40), Algorithm(Sha256Hmac), new byte[32]),
            "secret");

    [TestMethod]
    public void AnUnknownHmac_IsExit58()
    {
        AssertFailed(Unsupported, WithPbmac1(ClientFile(), Pbkdf2Of(), Algorithm("1.2.3.4"), new byte[32]), "secret");
        AssertFailed(Unsupported, WithPbmac1(ClientFile(), Pbkdf2Of(hmac: Algorithm("1.2.3.4")), Algorithm(Sha256Hmac), new byte[32]), "secret");

        // The MAC's own HMAC is looked up before the key length is judged.
        AssertFailed(Unsupported, WithPbmac1(ClientFile(), Pbkdf2Of(keyLength: 5), Algorithm("1.2.3.4"), new byte[32]), "secret");
    }

    [TestMethod]
    public void AnUnknownKeyDerivation_IsExit58() =>
        AssertFailed(
            ParseFailure + "11880106:PKCS12 routines::passed invalid argument",
            WithPbmac1(ClientFile(), Algorithm("1.3.6.1.4.1.11591.4.11"), Algorithm(Sha256Hmac), new byte[32]),
            "secret");

    [TestMethod]
    public void ASaltThatNamesASource_IsExit58()
    {
        var derivation = Sequence(ObjectIdentifier(Pbkdf2Oid), Sequence(Algorithm("1.2.3.4"), Integer(2), Integer(32), Algorithm(Sha256Hmac)));

        AssertFailed(NotParsed, WithPbmac1(ClientFile(), derivation, Algorithm(Sha256Hmac), new byte[32]), "secret");
    }

    [TestMethod]
    public void AFieldTooManyInTheParameters_IsExit58()
    {
        const string message = ParseFailure + "06800094:asn1 encoding routines::sequence length mismatch";
        var derivation = Sequence(ObjectIdentifier(Pbkdf2Oid), Sequence(OctetString(Salt), Integer(2), Integer(32), Algorithm(Sha256Hmac), Integer(7)));

        AssertFailed(message, WithPbmac1(ClientFile(), derivation, Algorithm(Sha256Hmac), new byte[32]), "secret");
        AssertFailed(message, WithPbmac1(ClientFile(), Pbkdf2Of(), Algorithm(Sha256Hmac), new byte[32], afterScheme: [Integer(7)]), "secret");
    }

    [TestMethod]
    public void AFieldTooManyAfterTheMac_IsNotRead()
    {
        var file = ClientFile();
        var mac = MacOver(file, "secret");

        var inTheMacData = WithPbmac1(file, Pbkdf2Of(), Algorithm(Sha256Hmac), mac, afterMac: [OctetString(Salt), Integer(1), Integer(7)]);
        var afterTheMacData = WithPbmac1(file, Pbkdf2Of(), Algorithm(Sha256Hmac), mac, afterMacData: [Integer(7)]);

        foreach (var contents in new[] { inTheMacData, afterTheMacData })
        {
            AssertFailed(NotRead, contents, "secret");

            // Where the platform's own look at the file does not refuse it first.
            Assert.AreEqual("error reading PKCS12 file 'client.p12'", Pkcs12Pbmac1.FindIn(contents)!.Refusal("client.p12", "secret"));
        }
    }

    // RFC 9579 section 4: the salt and the iteration count beside a PBMAC1 are not used.
    [TestMethod]
    public void TheIterationsBesideTheMac_MayBeAbsent()
    {
        var file = ClientFile();

        AssertLoaded(WithPbmac1(file, Pbkdf2Of(), Algorithm(Sha256Hmac), MacOver(file, "secret"), afterMac: [OctetString([])]), "secret");
    }

    [TestMethod]
    public void ASafeUnderALegacyScheme_IsRefusedOnceTheMacIsRight()
    {
        var rc2 = Sequence(ObjectIdentifier("1.2.840.113549.1.12.1.6"), Sequence(OctetString(Salt), Integer(1)));
        var contents = WithPbmac1Of(FileOf(UnopenableSafe(rc2)), "secret");

        AssertFailed(Unsupported, contents, "secret");
        AssertFailed(PassphraseBad, contents, "wrong");
    }

    [TestMethod]
    public void ASafeThatThePassphraseOfTheMacDoesNotOpen_IsNotDecrypted() =>
        AssertFailed(NotDecrypted, WithPbmac1Of(FileThatDoesNotDecryptWith("secret", "other"), "secret"), "secret");

    // curl opens the first and not the second, an OpenSSL defect that Curl does not copy (Known-Upstream-Curl-Defects.md).
    [TestMethod]
    [DataRow("")]
    [DataRow(null)]
    public void AFileWithAnEmptyPassphrase_IsLoaded(string? passphrase)
    {
        AssertLoaded(WithPbmac1Of(EncryptedFile("", PbeEncryptionAlgorithm.Aes256Cbc), ""), passphrase);
        AssertLoaded(WithPbmac1Of(EncryptedFile("", PbeEncryptionAlgorithm.TripleDes3KeyPkcs12), ""), passphrase);
    }

    [TestMethod]
    public void WithoutAMac_AWrongPassphraseIsNotDecrypted()
    {
        var contents = Pkcs12Structure.WithoutMac(FileThatDoesNotDecryptWith("wrong", "secret"));

        AssertLoaded(contents, "secret");
        AssertFailed(NotDecrypted, contents, "wrong");
    }

    // curl 8.24.0's LibreSSL build refuses every PBMAC1 (measured).
    [TestMethod]
    [DataRow(ClientCertificateLibrary.LibreSsl)]
    [DataRow(ClientCertificateLibrary.Schannel)]
    public void OnTheOtherLibraries_TheFileIsExit58(object library)
    {
        var (loaded, failure) = Load(Convert.FromBase64String(Pkcs12Pbmac1Files.ValidSha256), "1234", (ClientCertificateLibrary)library);

        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure!.ExitCode);
    }

    [TestMethod]
    public void AMalformedOrSignedFile_HasNoPbmac1AndIsNotSaidToLackAMac()
    {
        byte[] signed = Sequence(Integer(3), TypedValue("1.2.840.113549.1.7.2", OctetString([])));

        foreach (var contents in new[] { [0x30, 0x01], signed })
        {
            Assert.IsNull(Pkcs12Pbmac1.FindIn(contents));
            Assert.IsFalse(Pkcs12Structure.HasNoMac(contents));
        }
    }

    private void AssertLoaded(byte[] contents, string? passphrase)
    {
        var (loaded, failure) = Load(contents, passphrase);

        using (loaded)
        {
            Assert.IsNull(failure, failure?.ErrorMessage);
            Assert.IsTrue(loaded!.HasPrivateKey);
        }
    }

    private void AssertFailed(string message, byte[] contents, string? passphrase)
    {
        var (loaded, failure) = Load(contents, passphrase);

        Diagnostics.Assert("message", message, failure?.ErrorMessage);
        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure!.ExitCode);
        Assert.AreEqual(message, failure.ErrorMessage);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(
        byte[] contents, string? passphrase, ClientCertificateLibrary library = ClientCertificateLibrary.OpenSsl) =>
        ClientCertificateLoader.LoadAsOpenSslBuild(
            new TlsClientOptions(ClientCertificateBlob: contents, CertificateType: "P12", Passphrase: passphrase), securityLevel: 0, library);

    /// <summary>Makes a file with an RSA key and its certificate as the BCL writes them, which it reads on every platform.</summary>
    private static byte[] ClientFile(string passphrase = "secret") => EncryptedFile(passphrase, PbeEncryptionAlgorithm.Aes256Cbc);

    /// <summary>Makes a file with a MAC of the older kind, its RSA key and certificate encrypted.</summary>
    private static byte[] EncryptedFile(string passphrase, PbeEncryptionAlgorithm encryption)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        using var withKey = certificate.CopyWithPrivateKey(key);
        var hash = encryption == PbeEncryptionAlgorithm.TripleDes3KeyPkcs12 ? HashAlgorithmName.SHA1 : HashAlgorithmName.SHA256;
        return withKey.ExportPkcs12(new PbeParameters(encryption, hash, 2), passphrase);
    }

    /// <summary>Makes a file of <see cref="ClientFile" /> whose padding tells a wrong passphrase: about one in 256 decrypts to bytes that are no safe.</summary>
    private static byte[] FileThatDoesNotDecryptWith(string wrongPassphrase, string passphrase)
    {
        while (true)
        {
            var file = ClientFile(passphrase);
            try
            {
                Pkcs12Decryption.WithFirstKeyAlone(file, wrongPassphrase);
            }
            catch (AsnContentException)
            {
                continue;
            }
            catch (CryptographicException)
            {
                return file;
            }
        }
    }

    private static byte[] WithPbmac1Of(byte[] file, string passphrase) =>
        WithPbmac1(file, Pbkdf2Of(), Algorithm(Sha256Hmac), MacOver(file, passphrase));

    /// <summary>Writes the file with this PBMAC1 in place of any MAC it has.</summary>
    private static byte[] WithPbmac1(
        byte[] file, byte[] derivation, byte[] scheme, byte[] mac, byte[][]? afterScheme = null, byte[][]? afterMac = null, byte[][]? afterMacData = null)
    {
        var pbmac1 = Sequence(ObjectIdentifier("1.2.840.113549.1.5.14"), Sequence([derivation, scheme, .. afterScheme ?? []]));
        var macData = Sequence([Sequence(pbmac1, OctetString(mac)), .. afterMac ?? [OctetString(Salt), Integer(1)]]);
        var pfx = new AsnReader(file, AsnEncodingRules.BER).ReadSequence();
        return Sequence([pfx.ReadEncodedValue().ToArray(), pfx.ReadEncodedValue().ToArray(), macData, .. afterMacData ?? []]);
    }

    private static byte[] Pbkdf2Of(long iterations = 2, int keyLength = 32, byte[]? hmac = null) =>
        Sequence(ObjectIdentifier(Pbkdf2Oid), Sequence(OctetString(Salt), Integer(iterations), Integer(keyLength), hmac ?? Algorithm(Sha256Hmac)));

    private static byte[] MacOver(byte[] file, string passphrase, string mac = "SHA256", string derivation = "SHA256", int keyLength = 32)
    {
        var key = new byte[keyLength];
        Pbkdf2.DeriveKey(new(derivation), Encoding.UTF8.GetBytes(passphrase), Salt, 2, key);
        var value = new byte[HmacByHashName.HashSize(new(mac))];
        HmacByHashName.HashData(new(mac), key, Pkcs12Structure.ReadAuthenticatedSafe(file).AuthenticatedSafe, value);
        return value;
    }

    private static byte[] Algorithm(string oid) => Sequence(ObjectIdentifier(oid), Encode(writer => writer.WriteNull()));

    private static byte[] Integer(long value) => Encode(writer => writer.WriteInteger(value));
}
