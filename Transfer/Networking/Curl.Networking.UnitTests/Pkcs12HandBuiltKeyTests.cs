using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// BL-7257, measured with curl 8.24.0 on OpenSSL 3.5.10 against <c>openssl s_server -Verify 3</c>: a <c>--cert-type P12</c> file
/// whose key is one the BCL's PKCS#12 loader refuses - <c>id-RSASSA-PSS</c>, Ed25519, Ed448 or ML-DSA - is used as any other is,
/// with its key encrypted by PBES2, by PKCS#12's own triple DES scheme or not at all.
/// </summary>
[TestClass]
public sealed class Pkcs12HandBuiltKeyTests
{
    private const string Passphrase = "secret";

    private const string FileName = "client.p12";

    private const string PassphraseBad =
        "could not parse PKCS12 file, check password, OpenSSL error error:11800071:PKCS12 routines::mac verify failure";

    private const string CertificateMissing =
        "could not load PKCS12 client certificate, OpenSSL error error:0A0C0102:SSL routines::passed a null parameter";

    private const string DataOid = "1.2.840.113549.1.7.1";

    private const string KeyBagOid = "1.2.840.113549.1.12.10.1.1";

    private const string CertificateBagOid = "1.2.840.113549.1.12.10.1.3";

    private const string X509CertificateOid = "1.2.840.113549.1.9.22.1";

    // Written for this test by OpenSSL 3.5.5: openssl pkcs12 -export -inkey pss.key -in pss.pem -certfile root.pem, where pss.key is an
    // id-RSASSA-PSS key held to SHA-256 and a 32-byte salt, and root.pem holds CN=test root, which issued CN=client.
    private const string OpenSslPkcs12OfAnRsaPssKey = """
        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
        F9v6IX8CAggA
        """;

    // Written for this test by OpenSSL 3.5.5: openssl pkcs12 -export -keypbe PBE-SHA1-3DES -certpbe PBE-SHA1-3DES -macalg sha1, whose
    // Ed25519 key has the bytes 01 to 20 as its seed.
    private const string OpenSslPkcs12UnderTripleDes = """
        MIIC3gIBAzCCAqQGCSqGSIb3DQEHAaCCApUEggKRMIICjTCCAd8GCSqGSIb3DQEHBqCCAdAwggHMAgEAMIIBxQYJKoZIhvcNAQcB
        MBwGCiqGSIb3DQEMAQMwDgQIA04Y4FHvqmECAggAgIIBmCKxzALI04XpSHI6aY/NJOFta4edjOPxSMIX8mE6PN9y6H9J2iTNWpDl
        uGzs51dGvIGRTOcbSp3EvuqmIuWzEgj09bkcaeyZy5NuboA2wiF2M9+nqkoEWcr7k8qRbM9B+VeyXKlDIZGHpbXRgLTZ63I7lyfV
        yKzu854w2ehY8EJp015m+Y3jUEU+3IXNetXh9YsLB1+UNzoOyoJWZqcFAsVFeOFFQbvof92CHUU8vIdPCH+t51l8y9Jq4y9CmR0e
        Ar/P4Q6/lOHDpeUdzYQelrubvnIO/SoynQA4GEUDByh9E5czW20LzIwf91AH2Sn036sMCrYfdjgvWbSZuVLMr9F5x2Ta0dYFH2nY
        ZKEa2ZGBsjYyZFicq3rD2TDGUH+49vbPrDMq3bi80hOFsswKJc95Ck3EosTDEoLVxkBCboesemY1TMTtyk5hQUY2oDMhabJkcthT
        vqg4Elz1hJ6VPSY3cWKa39cFCh0lZ3UYAByeMhRpDRuyy07u27Uz9noDrt4c/4VYbQjxWtWRYNALAUOJu8eBpq7NODCBpwYJKoZI
        hvcNAQcBoIGZBIGWMIGTMIGQBgsqhkiG9w0BDAoBAqBaMFgwHAYKKoZIhvcNAQwBAzAOBAjR0eI3AIs2RQICCAAEOCJbMFnL5nZv
        nC372878IiJR4tmX0ZSbZ2iFQwDFzR7fZWSpIqA9X3ldvoHRYKuN/fNDjzUZSWUMMSUwIwYJKoZIhvcNAQkVMRYEFPKsB1/dTZSd
        gX65HtAJ+VqJPG7QMDEwITAJBgUrDgMCGgUABBS86k5ndb0seDRecFxP/XAE+V1j6QQI1wGKampz8IECAggA
        """;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void AnRsaPssKey_SignsWithItsSchemeAndSendsTheFilesOtherCertificates()
    {
        using var loaded = Load(Convert.FromBase64String(OpenSslPkcs12OfAnRsaPssKey));

        var client = HandBuiltTlsProvider.ToTlsClientCertificate(loaded)!;
        byte[] content = [1, 2, 3];
        var signature = client.SigningKey.Sign(TlsSignatureScheme.RsaPssPssSha256, content);
        using var publicKey = RSA.Create();
        publicKey.ImportRSAPublicKey(loaded.PublicKey.EncodedKeyValue.RawData, out _);
        Assert.AreEqual("CN=client", loaded.Subject);
        Assert.IsTrue(publicKey.VerifyData(content, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
        Assert.HasCount(2, client.CertificateChain);
        using var issuer = X509CertificateLoader.LoadCertificate(client.CertificateChain[1]);
        Assert.AreEqual("CN=test root", issuer.Subject);
    }

    [TestMethod]
    public void AKeyUnderPkcs12sTripleDes_Signs()
    {
        using var loaded = Load(Convert.FromBase64String(OpenSslPkcs12UnderTripleDes));

        Assert.IsTrue(HandBuiltTlsProvider.ToTlsClientCertificate(loaded)!.SigningKey.CanSign(TlsSignatureScheme.Ed25519));
    }

    [TestMethod]
    [DataRow(OpenSslPkcs12OfAnRsaPssKey, "wrong")]
    [DataRow(OpenSslPkcs12OfAnRsaPssKey, null)]
    [DataRow(OpenSslPkcs12UnderTripleDes, "wrong")]
    public void AWrongPassphrase_IsExit58(string file, string? passphrase) =>
        AssertFailed(PassphraseBad, Convert.FromBase64String(file), passphrase);

    [TestMethod]
    public void AnUnencryptedKeyWithoutAMac_IsLoaded()
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(HandBuiltPrivateKeyReader.RsaSsaPssOid, key.ExportRSAPublicKey());

        using var loaded = Load(Pfx([CertificateBag(certificate), KeyBag(PrivateKeyInfo(HandBuiltPrivateKeyReader.RsaSsaPssOid, key))]), null);

        Assert.IsInstanceOfType<HandBuiltKeyCertificate>(loaded);
    }

    // OpenSSL takes the certificate the key belongs to, wherever it is in the file.
    [TestMethod]
    public void TheCertificateOfTheKeyIsTheClientsWhereverItIs()
    {
        using var key = RSA.Create(2048);
        using var otherKey = RSA.Create(2048);
        using var certificate = CertificateFor(HandBuiltPrivateKeyReader.RsaSsaPssOid, key.ExportRSAPublicKey());
        using var another = CertificateFor(HandBuiltPrivateKeyReader.RsaSsaPssOid, otherKey.ExportRSAPublicKey());

        using var loaded = Load(Pfx(
            [CertificateBag(certificate), CertificateBag(another), KeyBag(PrivateKeyInfo(HandBuiltPrivateKeyReader.RsaSsaPssOid, key))]));

        CollectionAssert.AreEqual(certificate.RawData, loaded.RawData);
        CollectionAssert.AreEqual(another.RawData, HandBuiltTlsProvider.ToTlsClientCertificate(loaded)!.CertificateChain[1]);
    }

    [TestMethod]
    public void AKeyOfNoCertificateInTheFile_IsExit58()
    {
        using var key = RSA.Create(2048);
        using var otherKey = RSA.Create(2048);
        using var another = CertificateFor(HandBuiltPrivateKeyReader.RsaSsaPssOid, otherKey.ExportRSAPublicKey());

        AssertFailed(CertificateMissing, Pfx([CertificateBag(another), KeyBag(PrivateKeyInfo(HandBuiltPrivateKeyReader.RsaSsaPssOid, key))]), Passphrase);
    }

    [TestMethod]
    [DataRow(2, false)]
    [DataRow(1, true)]
    public void AKeyBelowTheSecurityLevel_IsExit58(int securityLevel, bool loads)
    {
        using var key = RSA.Create(1024);
        using var certificate = CertificateFor(HandBuiltPrivateKeyReader.RsaSsaPssOid, key.ExportRSAPublicKey());

        var (loaded, failure) = LoadContents(
            Pfx([CertificateBag(certificate), KeyBag(PrivateKeyInfo(HandBuiltPrivateKeyReader.RsaSsaPssOid, key))]), Passphrase, securityLevel);

        using (loaded)
        {
            Assert.AreEqual(loads, loaded is not null);
            Assert.AreEqual(loads ? null : TlsFailureMessages.OpenSslPkcs12ClientKeyTooSmall, failure?.ErrorMessage);
        }
    }

    // An RSA key beside a certificate of an RSASSA-PSS authority: the key is the BCL's to load.
    [TestMethod]
    public void AnRsaKeyBesideAnRsaPssCertificate_IsLoadedByTheBaseClassLibrary()
    {
        using var key = RSA.Create(2048);
        using var authorityKey = RSA.Create(2048);
        using var certificate = CertificateFor("1.2.840.113549.1.1.1", key.ExportRSAPublicKey());
        using var authority = CertificateFor(HandBuiltPrivateKeyReader.RsaSsaPssOid, authorityKey.ExportRSAPublicKey());
        using var withKey = certificate.CopyWithPrivateKey(key);

        using var loaded = Load(new X509Certificate2Collection { withKey, authority }.Export(X509ContentType.Pkcs12, Passphrase)!);

        Assert.IsNotInstanceOfType<HandBuiltKeyCertificate>(loaded);
        Assert.IsTrue(loaded.HasPrivateKey);
        CollectionAssert.AreEqual(certificate.RawData, loaded.RawData);
    }

    [TestMethod]
    public void AFileWithoutAKey_HoldsNone()
    {
        using var key = RSA.Create(2048);
        using var certificate = CertificateFor(HandBuiltPrivateKeyReader.RsaSsaPssOid, key.ExportRSAPublicKey());

        Assert.IsNull(Pkcs12FirstPrivateKey.Read(Pfx([CertificateBag(certificate)]), Passphrase));
    }

    [TestMethod]
    [DataRow("no PFX")]
    [DataRow("signed content")]
    [DataRow("no PrivateKeyInfo")]
    public void AMalformedFile_IsACryptographicException(string malformation)
    {
        Assert.ThrowsExactly<CryptographicException>(() => malformation switch
        {
            "no PFX" => Pkcs12FirstPrivateKey.Read([0x30, 0x01], Passphrase),
            "signed content" => Pkcs12FirstPrivateKey.Read(Pfx([], "1.2.840.113549.1.7.2"), Passphrase),
            _ => System.Text.Encoding.ASCII.GetBytes(HandBuiltPrivateKeyReader.AlgorithmOf([0x30, 0x01])),
        });
    }

    private X509Certificate2 Load(byte[] contents, string? passphrase = Passphrase)
    {
        var (loaded, failure) = LoadContents(contents, passphrase);
        Assert.IsNull(failure, failure?.ErrorMessage);
        return loaded!;
    }

    private void AssertFailed(string message, byte[] contents, string? passphrase)
    {
        var (loaded, failure) = LoadContents(contents, passphrase);

        Assert.IsNull(loaded);
        Diagnostics.Assert("message", message, failure?.ErrorMessage);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure!.ExitCode);
        Assert.AreEqual(message, failure.ErrorMessage);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) LoadContents(byte[] contents, string? passphrase, int securityLevel = 2) =>
        ClientCertificateLoader.LoadAsOpenSslBuild(
            new TlsClientOptions(ClientCertificateBlob: contents, CertificateType: "P12", Passphrase: passphrase), securityLevel);

    private static X509Certificate2 CertificateFor(string keyAlgorithmOid, byte[] publicKey)
    {
        using var issuerKey = RSA.Create(2048);
        var subjectPublicKey = new PublicKey(new Oid(keyAlgorithmOid), null, new AsnEncodedData(publicKey));
        return new CertificateRequest(new X500DistinguishedName("CN=client"), subjectPublicKey, HashAlgorithmName.SHA256).Create(
            new X500DistinguishedName("CN=issuer"),
            X509SignatureGenerator.CreateForRSA(issuerKey, RSASignaturePadding.Pkcs1),
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1),
            RandomNumberGenerator.GetBytes(8));
    }

    private static byte[] PrivateKeyInfo(string keyAlgorithmOid, RSA key) => Encode(writer =>
    {
        using (writer.PushSequence())
        {
            writer.WriteInteger(0);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(keyAlgorithmOid);
            }

            writer.WriteOctetString(key.ExportRSAPrivateKey());
        }
    });

    private static byte[] KeyBag(byte[] privateKeyInfo) => Tagged(KeyBagOid, privateKeyInfo);

    private static byte[] CertificateBag(X509Certificate2 certificate) => Tagged(CertificateBagOid, Tagged(X509CertificateOid, OctetString(certificate.RawData)));

    // A PFX without a MAC whose one safe holds the bags unencrypted.
    private static byte[] Pfx(byte[][] bags, string safeContentType = DataOid)
    {
        var safeContents = Encode(writer => WriteSequence(writer, bags));
        var safes = Encode(writer => WriteSequence(writer, [Tagged(safeContentType, OctetString(safeContents))]));
        return Encode(writer =>
        {
            using (writer.PushSequence())
            {
                writer.WriteInteger(3);
                writer.WriteEncodedValue(Tagged(DataOid, OctetString(safes)));
            }
        });
    }

    // SEQUENCE { OBJECT IDENTIFIER, [0] EXPLICIT value }: a ContentInfo, a SafeBag and a CertBag alike.
    private static byte[] Tagged(string oid, byte[] value) => Encode(writer =>
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(oid);
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)))
            {
                writer.WriteEncodedValue(value);
            }
        }
    });

    private static void WriteSequence(AsnWriter writer, byte[][] values)
    {
        using (writer.PushSequence())
        {
            foreach (var value in values)
            {
                writer.WriteEncodedValue(value);
            }
        }
    }

    private static byte[] OctetString(byte[] contents) => Encode(writer => writer.WriteOctetString(contents));

    private static byte[] Encode(Action<AsnWriter> write)
    {
        AsnWriter writer = new(AsnEncodingRules.DER);
        write(writer);
        return writer.Encode();
    }
}
