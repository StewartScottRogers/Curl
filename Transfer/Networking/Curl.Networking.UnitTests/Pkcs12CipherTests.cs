using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Cryptography;
using Curl.Protocol.Abstractions;
using Curl.Testing;

using static Curl.Networking.Pkcs12FileBuilder;

namespace Curl.Networking;

/// <summary>
/// BL-7315, measured with curl 8.24.0 on OpenSSL 3.5.10 and 4.1.1: a <c>--cert-type P12</c> file is used whichever cipher of OpenSSL's
/// default provider it is under, and a passphrase that does not open it is exit 58.
/// </summary>
[TestClass]
public sealed class Pkcs12CipherTests
{
    private const string Rsa = "1.2.840.113549.1.1.1";

    private const string Passphrase = OpenSslEncryptedKeys.Passphrase;

    private const string PassphraseBad = "could not parse PKCS12 file, check password, OpenSSL error error:11800071:PKCS12 routines::mac verify failure";

    private const string NotDecrypted = "could not parse PKCS12 file, check password, OpenSSL error error:1C800064:Provider routines::bad decrypt";

    private const string WrongTag = "could not parse PKCS12 file, check password, OpenSSL error error:068000A8:asn1 encoding routines::wrong tag";

    private const string EncryptionUnsupported = "could not parse PKCS12 file, check password, OpenSSL error error:0308010C:digital envelope routines::unsupported";

    // Written for this test by OpenSSL 3.5.9: openssl pkcs12 -export -keypbe <cipher> -certpbe <cipher>, with an EC P-256 key.
    private const string OpenSslFileUnderAria256Cbc = """
        MIIE3AIBAzCCBJIGCSqGSIb3DQEHAaCCBIMEggR/MIIEezCCAyoGCSqGSIb3DQEHBqCCAxswggMXAgEAMIIDEAYJKoZIhvcNAQcBMF8G
        CSqGSIb3DQEFDTBSMDEGCSqGSIb3DQEFDDAkBBCp9OSmLQ9CyuTupH2J03IiAgIIADAMBggqhkiG9w0CCQUAMB0GCSqDGoyabgEBDAQQ
        IMX55+7VjrsRl0wn6Y+17oCCAqA8WwAUqBvFfAuIKAK8VNcyPBtVVIZ+jWiGyVEgccM6d6NPLnh0eDghKT03DIvrsEq6aravEjU5B50H
        4anVOE3d5TtRpKu/ebGaJlWeWg1xRG0scwmgArOi01cbBH/yKg2L1fryAWbiiL4ZyxGUOmzQfy3kG2lNk4lVEgJdGT22egZ1uZhtySlw
        rTbNBRETmJaQ29v9+Imcp3+jjQy8KW5z3IPDT2uq+ldrOK06aVlGhWuEgyUeorryBlxVZzjcdcgS4R+iLAF7cQXtHATaFqQyfNzbmhJ7
        bJOV1E1yRmMKPd6ZqnKCJBfr3w1wer8rsoqorHoLiqDSs2NYWS7RkaZiYfXbSnWVNr3nZS5RLUZsbuCXXkyVvulM9U+AqmW3r9OmDZSL
        RayC+dqXzmR+XVT7KyT4NL7TQ4EvUSrbxf8rI1+h59XzuhP/btDoQOV78Jb4nEv04dP9HLHxCKj9AbFiC0UhD0MdVaZgtf75cjSbHt/c
        zbI1Yxf1pqjZpKyVJM+b1if2UecAywF4OnTnkWn8DOmNr/5p+NoQtVzNv7YaOPDxnJZ4V5AwgWWmQOzwAI7JrELQfveU45Ld9wAhTIiH
        N5X/Ik8S1W/kkA6cb2NPLgoMzwDf5/FhNEugcC7BqsR+g/tLSh11qKFsUsEo9Xa1OPnPa1RPiEDhHVuKZbRMpFWQMdCspB9uMRtZX5uR
        s4zE0J1Tt0Eufvuhc3t7qPwJL2Z0NDqpkV6Lbxt+NXiiFJUMgXj1hb3zlnelPfe6sxUCexVu94lZdBQ0clPX8Z0T6kLPOsSLVhIMEi4N
        ujl46Rld7eIdwKCZOLJL0ONmJKXiPsqnJhj3b0q72fwhUz8VrHtcOoUBk5enz9JXfaeecULduy526q48iuPpm5LJW9wwggFJBgkqhkiG
        9w0BBwGgggE6BIIBNjCCATIwggEuBgsqhkiG9w0BDAoBAqCB9zCB9DBfBgkqhkiG9w0BBQ0wUjAxBgkqhkiG9w0BBQwwJAQQhcgcptYG
        pekH9Re0MTbTGQICCAAwDAYIKoZIhvcNAgkFADAdBgkqgxqMmm4BAQwEEKZFT2bUS1SLXcBqdFbmWbwEgZDTABGRX9DgzUfIVmOqbNzZ
        v96dxcECSvMrJaOC2y+YCpdjhCXRxRQrswrlJgAEdNSkWJi7iZd0snqgYAwSfWE1xQAnX5Yndf2eY8RJmDbfjB4NIwiv71SK0JchAC0O
        GFwaSJSTbQ/wZGp+MJ0aM9MiknsorJNrJitUfyUn3DVb62gnkr4/bHziFqqDDUkaewQxJTAjBgkqhkiG9w0BCRUxFgQUTWEZvR8HWGLg
        QcmQI0r8nQ/byYkwQTAxMA0GCWCGSAFlAwQCAQUABCA8ttOQaJvm1dDOeRcxTOXL9OsinU+XampfQXT3r3GeAwQI4g2/p6aJW58CAggA
        """;

    private const string OpenSslFileUnderCamellia256Cbc = """
        MIIE4AIBAzCCBJYGCSqGSIb3DQEHAaCCBIcEggSDMIIEfzCCAywGCSqGSIb3DQEHBqCCAx0wggMZAgEAMIIDEgYJKoZIhvcNAQcBMGEG
        CSqGSIb3DQEFDTBUMDEGCSqGSIb3DQEFDDAkBBCO3zWrYDzftVlJCacCMli1AgIIADAMBggqhkiG9w0CCQUAMB8GCyqDCIyaSz0BAQEE
        BBAdZ8JHPt6XsDHxKBCVyl7NgIICoAisE1/Yf0daMRnXTGapqnOQu6Q/l0w4QBrrwT+sbCnuwaa0TVqCZQr0KcfGmNJwVkTdVcM3UezP
        5zynnbLEIarOhBe7TAfIj3ybA5QhGIZGGJbE42I1HOTWV3UQa1EYvQW9FGlY4UTQyBez2Dah8KFynLx+AfFDQb5qgkl4fb6QpMLvPvL+
        +ZACBoqk4tkWdJ2iXKlyrjvMExCJtPbAOW1SUznGRbIlPOW3JDJyUaRrUGPxLe6Q5xoNJjEkDd+uPMP80n0uQzyE8E91d0LpUg+/N+Ii
        zmVfJlexCWsXtNDpMxHWPrA2UORGUzW1PQ3cit2LaYxvHs6Lo96LOPn0aa2W/NY7KKkIy1EJXcDD1j2AZ4SzLPebLffK9MH2fFGF15nt
        oPy3wj4CQSG8JUfzeCqzXpW5ZaMUsvfr6GLaWcR1B+TvsTS1InT7I+RSfXIh9qe1m1ZoxyjDl/cLIKwTKqZiY8/DP9ENEMN8RW7WdvJq
        NLh3XTXnluS9kDHYpVmxrXU+XEwmekKAqsZhtK7JgGG5Omy0dotyd3pi5hZMR4atki3hpREM/tmKTsz53Bse8AWJ1AD/gszo8WWqkxKo
        HNmRGK+7wLH0VzKefxWZO6zODUN7daAZ318PsbBQrxUMlsDb6cFr+bZlOSDVMj3Nr1iVCgcYAGM7B8yuUSvaJtyIYbzjqavssR06yIY5
        MLzb9m7LoA3lj63mC2QZ9yjttov7qzgbgNrrSLqoEc+6iLdMe3UFDshrVfQNZs3fGkdVewGogmZMN1WEklvy1nGSd/XTrNccVMSKxVo8
        X/+DTdvIfLLYHTq1QtDDNCEgkUKmhbLLgdNVot+x73O4IalaA2XDyUyXz/WOTW2Dh+ql0fqsliRF1Gs5RUK8xVOGKmwckDCCAUsGCSqG
        SIb3DQEHAaCCATwEggE4MIIBNDCCATAGCyqGSIb3DQEMCgECoIH5MIH2MGEGCSqGSIb3DQEFDTBUMDEGCSqGSIb3DQEFDDAkBBD4C8fe
        6zLjavANesEy9fSiAgIIADAMBggqhkiG9w0CCQUAMB8GCyqDCIyaSz0BAQEEBBD1+KRQGSRu0oXpgpsz8zSvBIGQfuTOcvN4J02VNwar
        0NOwXMO5SAjC9hyHYotDHIb3/r7ZcTqJwWD1hx4HanEAXoyWhRXwNe9H4iO9YTe27TJe5h+xylUj/2d8QtUBNGNWaQVtsTD4O2t+3GVJ
        KsdNaEKxxTyy0t1YGWdUxvf15jrFNDMmm1qvpqTuTTxkBvRwW71+dakxqBrU9H7Ms5BJ+TcXMSUwIwYJKoZIhvcNAQkVMRYEFE1hGb0f
        B1hi4EHJkCNK/J0P28mJMEEwMTANBglghkgBZQMEAgEFAAQgvg3SfSVPCtjC2gjYAyMjRCUzUaijvAcg1MF4gcrmMb4ECM3aN4in9aMv
        AgIIAA==
        """;

    private const string OpenSslFileUnderSm4Cbc = """
        MIIE2gIBAzCCBJAGCSqGSIb3DQEHAaCCBIEEggR9MIIEeTCCAykGCSqGSIb3DQEHBqCCAxowggMWAgEAMIIDDwYJKoZIhvcNAQcBMF4G
        CSqGSIb3DQEFDTBRMDEGCSqGSIb3DQEFDDAkBBCyfgaf6W3cK3AjbeKWgcAYAgIIADAMBggqhkiG9w0CCQUAMBwGCCqBHM9VAWgCBBCE
        giVFCcNk2id8d6mxHga1gIICoJ5qzg5tu8TwltDnO06FVVHPS3M6Fa/6YiTLOJTWXluSg5vYy9IXnYmo7+BsBcmPCdUCsrDjguNxblAQ
        mr5jAzjNvBlL7wQmbCAE7sEt1ngzBRwu5n6d1mp1H0NvycD3sY0sEKFj7spUGzNXZIVH4EchNYjlpcO4UOb7oFECun6X6dFi2PzCx2HQ
        ATdldaa5Tl3p9H3ZgnDQhEC4y9Foe15Xs/dINPG9VchC+IQfHWMkhdHZX4s1J7TIBXhKB5VXsR4FuIHyJbNo6MpHcVJwR/y+YsT6ssMp
        QRjZNRXi+Clckd6Hd+t7abBMfGB2HXXxKhgD+AOjrsaHmztOZIQy81ft+zXYRQKovmfVmsNqIDD+IJ4Do9XJyao5ygjUuFYTfhnkyN6V
        xeYNlc0mlNe4MJEFPwzj9F2iRj6IZLam0XICmo7jn7kghS5apqrTHAPXjXMHGhmx/p3lRF6IBMApYahNrWAWWGzeYATA9bMBdnXvYI1g
        N4//ZVTGVWd7l7Q+zK+SWXQnYy7SUmdHsuLBBxUfwutWfS85hXd65SGrQWMMEfhebGDarMZ6bRbTa/atSQ5xtRlEqAfI8V/wgqngnNaT
        WvJ5VqsfMBk4EpLZwCF8XgVOoK1Y+x1NUOFWfnMyxHbOgBMJWw/bAv86sW8LiuumTgJ6Qn6Lc7fgTuXsT76AVKQ55iRrzEMwZKHVdIoq
        yS+f4hjZA6tR1UrU4wZGpoeMh//0ZDXAjeLFauKOKUH5RVUWoZbah0U/AN2vGhTksj5PNZveLu+mdd7xBFKeIlUaIeRaNzlr3XMiVAfC
        B/I7DkL6cX/wIGh2bugle6GaMKHfyEIY1tqLcouUbWA14fp+bdvr+OPDAS7yEOBKn4AQXUojWx9ZsPzD/halntqswTCCAUgGCSqGSIb3
        DQEHAaCCATkEggE1MIIBMTCCAS0GCyqGSIb3DQEMCgECoIH2MIHzMF4GCSqGSIb3DQEFDTBRMDEGCSqGSIb3DQEFDDAkBBAt2pCI6Om6
        Q615++12ehuZAgIIADAMBggqhkiG9w0CCQUAMBwGCCqBHM9VAWgCBBCW3cEHeSAxWrsytsgEHOKsBIGQD8lWkgFyjEmFtDqUGQ2/my2o
        C1I26/115Zb+HyR2+4yzNT0qeCAiKvDYX7TAuoUHPfszxvkcpvcLPsQnIRaJwJOJMy+2GelXaq4pONT+u72yj2XNk9qu+TJANaQKR15H
        vnsXCinxL3ZIwZAoaVLWieGpI2g+I4u+PMpeMAz3ROx+sTrxBty5pXnFuSETorNGMSUwIwYJKoZIhvcNAQkVMRYEFE1hGb0fB1hi4EHJ
        kCNK/J0P28mJMEEwMTANBglghkgBZQMEAgEFAAQg9HzAIvwaeyQi1Q2i4NDf2tMMSEi1/dwZh3aKopqtulgECOIEQxo/jjOgAgIIAA==
        """;

    private static readonly byte[] Salt = [1, 2, 3, 4, 5, 6, 7, 8];

    private static readonly byte[] InitializationVector = [.. Enumerable.Range(0x60, 16).Select(value => (byte)value)];

    private delegate byte[] BlockEncryption(byte[] block);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    public static IEnumerable<object[]> CiphersAndKeys() =>
        from cipher in OpenSslEncryptedKeys.OfDefaultProvider()
        from keyAlgorithm in new[] { Rsa, HandBuiltPrivateKeyReader.RsaSsaPssOid }
        select new[] { cipher[0], cipher[1], keyAlgorithm };

    [TestMethod]
    [DynamicData(nameof(OpenSslEncryptedKeys.OfDefaultProvider), typeof(OpenSslEncryptedKeys))]
    public void AKeyOpenSslEncrypted_IsDecryptedWithItsPassphraseAlone(string cipher, string key)
    {
        Diagnostics.Arrange("cipher", cipher);
        byte[] encrypted = Convert.FromBase64String(key);

        Assert.AreEqual(OpenSslEncryptedKeys.PrivateKeyInfo, Convert.ToHexString(EncryptedPrivateKeyInfoDecryption.Decrypt(encrypted, Passphrase)));
        Assert.AreNotEqual(OpenSslEncryptedKeys.PrivateKeyInfo, DecryptedOrNothing(encrypted, "wrong"));
        for (var length = 0; length < encrypted.Length; length++)
        {
            Assert.AreEqual(string.Empty, DecryptedOrNothing(encrypted[..length], Passphrase), $"{length} bytes");
        }
    }

    [TestMethod]
    [DynamicData(nameof(CiphersAndKeys))]
    public void AFileUnderTheCipher_IsLoadedWithItsPassphraseAlone(string cipher, string openSslKey, string keyAlgorithm)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(keyAlgorithm, key.ExportRSAPublicKey());
        using var issuer = CertificateFor(Rsa, key.ExportRSAPublicKey()[..^1]);
        string oid = OpenSslEncryptedKeys.CipherOf(Convert.FromBase64String(openSslKey));
        byte[] keyInfo = keyAlgorithm == Rsa ? key.ExportPkcs8PrivateKey() : PrivateKeyInfo(keyAlgorithm, key);
        byte[][] safes =
        [
            EncryptedSafe(Algorithm(cipher, oid), Encrypt(cipher, Sequence(CertificateBag(certificate), CertificateBag(issuer)))),
            Safe(EncryptedKeyBag(Algorithm(cipher, oid), Encrypt(cipher, keyInfo))),
        ];

        foreach (var contents in new[] { FileOf(safes), WithMac(Passphrase, safes) })
        {
            var (loaded, failure) = Load(contents, Passphrase);
            using (loaded)
            {
                Assert.IsNull(failure, failure?.ErrorMessage);
                Assert.IsTrue(loaded!.HasPrivateKey || loaded is HandBuiltKeyCertificate);
                CollectionAssert.AreEqual(certificate.RawData, loaded.RawData);
                Assert.HasCount(2, HandBuiltTlsProvider.ToTlsClientCertificate(loaded)!.CertificateChain);
            }
        }

        AssertFailed(PassphraseBad, WithMac(Passphrase, safes), "wrong");
        AssertFailed(PassphraseBad, WithMac(Passphrase, safes), null);
    }

    [TestMethod]
    [DataRow(OpenSslFileUnderAria256Cbc)]
    [DataRow(OpenSslFileUnderCamellia256Cbc)]
    [DataRow(OpenSslFileUnderSm4Cbc)]
    public void AFileOpenSslWrote_IsLoadedWithItsPassphraseAlone(string file)
    {
        byte[] contents = Convert.FromBase64String(file);

        var (loaded, failure) = Load(contents, Passphrase);

        using (loaded)
        {
            Assert.IsNull(failure, failure?.ErrorMessage);
            Assert.IsTrue(loaded!.HasPrivateKey);
        }

        AssertFailed(PassphraseBad, contents, "wrong");
    }

    // The certificates may be under a cipher of the base class library and the key under another, or the reverse.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AFileUnderTheCipherInOnePlaceAlone_IsLoaded(bool isKeyUnderIt)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        byte[] algorithm = Algorithm("SM4-CBC", "1.2.156.10197.1.104.2");
        var keyBag = isKeyUnderIt ? EncryptedKeyBag(algorithm, Encrypt("SM4-CBC", key.ExportPkcs8PrivateKey())) : KeyBag(key.ExportPkcs8PrivateKey());
        var certificates = isKeyUnderIt ? Safe(CertificateBag(certificate)) : EncryptedSafe(algorithm, Encrypt("SM4-CBC", Sequence(CertificateBag(certificate))));

        // A second key is not decrypted, so its scheme does not matter.
        var (loaded, failure) = Load(FileOf(certificates, Safe(keyBag, UnopenableKeyBag(Algorithm("RC2", "1.2.840.113549.3.2")))), Passphrase);

        using (loaded)
        {
            Assert.IsNull(failure, failure?.ErrorMessage);
            Assert.IsTrue(loaded!.HasPrivateKey);
        }
    }

    [TestMethod]
    [DataRow("SM4-CBC", "1.2.156.10197.1.104.2", NotDecrypted)]
    [DataRow("ARIA-128-ECB", "1.2.410.200046.1.1.1", NotDecrypted)]
    [DataRow("AES-128-OFB", "2.16.840.1.101.3.4.1.3", WrongTag)]
    [DataRow("SM4-CTR", "1.2.156.10197.1.104.7", WrongTag)]
    [DataRow("SEED-CBC", "1.2.410.200004.1.4", EncryptionUnsupported)]
    [DataRow("IDEA-CBC", "1.3.6.1.4.1.188.7.1.1.2", EncryptionUnsupported)]
    public void WithoutAMac_AFileThePassphraseDoesNotDecrypt_IsExit58(string cipher, string oid, string message)
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(Rsa, key.ExportRSAPublicKey());
        byte[] algorithm = Algorithm(cipher, oid);

        AssertFailed(message, FileOf(Safe(CertificateBag(certificate), UnopenableKeyBag(algorithm))), Passphrase);
        AssertFailed(message, FileOf(UnopenableSafe(algorithm), Safe(KeyBag(key.ExportPkcs8PrivateKey()))), Passphrase);
        AssertFailed(message, FileOf(UnopenableSafe(algorithm), Safe(KeyBag(key.ExportPkcs8PrivateKey()))), null);
    }

    [TestMethod]
    public void AnInitializationVectorOfAnotherLength_IsRefused()
    {
        byte[] algorithm = Pbes2(Sequence(ObjectIdentifier("1.2.156.10197.1.104.2"), OctetString(new byte[8])));

        Assert.ThrowsExactly<CryptographicException>(() => EncryptedPrivateKeyInfoDecryption.Decrypt(Sequence(algorithm, OctetString(new byte[16])), Passphrase));
    }

    // RFC 8018 section 6.1.1: 1 to 16 bytes, each of that number.
    [TestMethod]
    [DataRow("")]
    [DataRow("0102030405060708090A0B0C0D0E0F00")]
    [DataRow("11111111111111111111111111111111")]
    [DataRow("0102030405060708090A0B0C0D0E0302")]
    public void PaddingThatIsNone_IsRefused(string padded)
    {
        var encryptBlock = BlockEncryptionOf("SM4", KeyOf(16));
        byte[] ciphertext = [.. Convert.FromHexString(padded).Chunk(16).SelectMany(block => encryptBlock(block))];
        byte[] encrypted = Sequence(Algorithm("SM4-ECB", "1.2.156.10197.1.104.1"), OctetString(ciphertext));

        Assert.ThrowsExactly<CryptographicException>(() => EncryptedPrivateKeyInfoDecryption.Decrypt(encrypted, Passphrase));
    }

    private void AssertFailed(string message, byte[] contents, string? passphrase)
    {
        var (loaded, failure) = Load(contents, passphrase);

        Diagnostics.Assert("message", message, failure?.ErrorMessage);
        Assert.IsNull(loaded);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure!.ExitCode);
        Assert.AreEqual(message, failure.ErrorMessage);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(byte[] contents, string? passphrase) =>
        ClientCertificateLoader.LoadAsOpenSslBuild(
            new TlsClientOptions(ClientCertificateBlob: contents, CertificateType: "P12", Passphrase: passphrase), securityLevel: 0);

    private static string DecryptedOrNothing(byte[] encrypted, string passphrase)
    {
        try
        {
            return Convert.ToHexString(EncryptedPrivateKeyInfoDecryption.Decrypt(encrypted, passphrase));
        }
        catch (CryptographicException)
        {
            return string.Empty;
        }
    }

    // The passphrase-based encryption of a cipher by OpenSSL's name for it.
    private static byte[] Algorithm(string cipher, string oid) => Pbes2(
        cipher.Contains("wrap", StringComparison.Ordinal) ? Sequence(ObjectIdentifier(oid))
        : Sequence(ObjectIdentifier(oid), OctetString(cipher.EndsWith("ECB", StringComparison.Ordinal) || cipher == "DES-EDE" ? [] : InitializationVector[..BlockLength(cipher)])));

    // PBKDF2 with HMAC-SHA-1, the default, and one iteration.
    private static byte[] Pbes2(byte[] encryptionScheme) => Sequence(
        ObjectIdentifier("1.2.840.113549.1.5.13"),
        Sequence(
            Sequence(ObjectIdentifier("1.2.840.113549.1.5.12"), Sequence(OctetString(Salt), Encode(writer => writer.WriteInteger(1)))),
            encryptionScheme));

    private static int BlockLength(string cipher) => cipher.StartsWith("DES", StringComparison.Ordinal) ? 8 : 16;

    private static byte[] Encrypt(string cipher, byte[] content)
    {
        var parts = cipher.Split('-');
        var keyLength = cipher switch
        {
            "DES-EDE" => 16,
            "DES-EDE3-CBC" => 24,
            _ => parts[0] switch { "SM4" => 16, "id" => int.Parse(parts[1][3..], null) / 8, _ => int.Parse(parts[1], null) / 8 },
        };
        var key = KeyOf(keyLength);
        if (parts[0] == "id")
        {
            using var aes = Aes.Create();
            aes.SetKey(key);
            return aes.EncryptKeyWrapPadded(content);
        }

        var encryptBlock = BlockEncryptionOf(parts[0], key);
        return cipher == "DES-EDE" ? EncryptEcb(encryptBlock, 8, content) : parts[^1] switch
        {
            "ECB" => EncryptEcb(encryptBlock, 16, content),
            "CBC" => EncryptCbc(encryptBlock, BlockLength(cipher), content),
            "CFB" => EncryptCfb(encryptBlock, content),
            "OFB" => ApplyKeyStream(content, previous => encryptBlock(previous), isFeedback: true),
            _ => ApplyKeyStream(content, previous => encryptBlock(previous), isFeedback: false),
        };
    }

    private static byte[] KeyOf(int length) => Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(Passphrase), Salt, 1, HashAlgorithmName.SHA1, length);

    private static BlockEncryption BlockEncryptionOf(string family, byte[] key)
    {
        byte[] Through(BlockTransform transform, byte[] block)
        {
            byte[] result = new byte[block.Length];
            transform(block, result);
            return result;
        }

        switch (family)
        {
            case "ARIA":
                Aria aria = new(key);
                return block => Through(aria.EncryptBlock, block);
            case "CAMELLIA":
                Camellia camellia = new(key);
                return block => Through(camellia.EncryptBlock, block);
            case "SM4":
                Sm4 sm4 = new(key);
                return block => Through(sm4.EncryptBlock, block);
            default:
                SymmetricAlgorithm algorithm = family == "AES" ? Aes.Create() : TripleDES.Create();
                algorithm.Key = key.Length == 16 && family == "DES" ? [.. key, .. key[..8]] : key;
                return block => algorithm.EncryptEcb(block, PaddingMode.None);
        }
    }

    private static byte[] EncryptEcb(BlockEncryption encryptBlock, int blockLength, byte[] content) =>
        [.. Padded(content, blockLength).Chunk(blockLength).SelectMany(block => encryptBlock(block))];

    private static byte[] EncryptCbc(BlockEncryption encryptBlock, int blockLength, byte[] content)
    {
        List<byte> ciphertext = [];
        byte[] previous = InitializationVector[..blockLength];
        foreach (var block in Padded(content, blockLength).Chunk(blockLength))
        {
            previous = encryptBlock(ExclusiveOr(block, previous));
            ciphertext.AddRange(previous);
        }

        return [.. ciphertext];
    }

    private static byte[] EncryptCfb(BlockEncryption encryptBlock, byte[] content)
    {
        List<byte> ciphertext = [];
        byte[] previous = InitializationVector;
        foreach (var block in content.Chunk(previous.Length))
        {
            previous = ExclusiveOr(block, encryptBlock(previous));
            ciphertext.AddRange(previous);
        }

        return [.. ciphertext];
    }

    // The counter's low 32 bits are enough here.
    private static byte[] ApplyKeyStream(byte[] content, BlockEncryption encryptBlock, bool isFeedback)
    {
        List<byte> result = [];
        byte[] input = [.. InitializationVector];
        foreach (var block in content.Chunk(input.Length))
        {
            var keyStream = encryptBlock(input);
            result.AddRange(ExclusiveOr(block, keyStream));
            if (isFeedback)
            {
                input = keyStream;
            }
            else
            {
                BinaryPrimitives.WriteUInt32BigEndian(input.AsSpan(12), BinaryPrimitives.ReadUInt32BigEndian(input.AsSpan(12)) + 1);
            }
        }

        return [.. result];
    }

    private static byte[] ExclusiveOr(byte[] block, byte[] other) => [.. block.Zip(other, (left, right) => (byte)(left ^ right))];

    private static byte[] Padded(byte[] content, int blockLength)
    {
        var padding = blockLength - (content.Length % blockLength);
        return [.. content, .. Enumerable.Repeat((byte)padding, padding)];
    }
}
