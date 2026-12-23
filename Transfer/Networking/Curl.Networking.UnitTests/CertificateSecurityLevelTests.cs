using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// Pins the highest OpenSSL security level each key and signature reaches, measured with
/// <c>openssl verify -auth_level</c> on OpenSSL 3.5.10 (STD-519, BL-6975, ADR-1684).
/// </summary>
[TestClass]
public sealed class CertificateSecurityLevelTests
{
    private const string RsassaPss = "1.2.840.113549.1.1.10";

    private const string Sha256 = "2.16.840.1.101.3.4.2.1";

    [TestMethod]
    [DataRow(512, 0)]
    [DataRow(919, 0)]
    [DataRow(920, 1)]
    [DataRow(1024, 1)]
    [DataRow(1962, 1)]
    [DataRow(1963, 2)]
    [DataRow(2048, 2)]
    [DataRow(2670, 2)]
    [DataRow(2671, 3)]
    [DataRow(4096, 3)]
    [DataRow(6946, 3)]
    [DataRow(6947, 4)]
    [DataRow(13913, 4)]
    [DataRow(13914, 5)]
    public void OfPublicKeyInfo_RsaModulus_IsTheLevelOpenSslGivesItsSize(int modulusBits, int expected)
    {
        var rsa = RsaPublicKeyInfo("1.2.840.113549.1.1.1", modulusBits);
        var rsaPss = RsaPublicKeyInfo(RsassaPss, modulusBits);

        Assert.AreEqual(expected, CertificateSecurityLevel.OfPublicKeyInfo(rsa));
        Assert.AreEqual(expected, CertificateSecurityLevel.OfPublicKeyInfo(rsaPss));
    }

    [TestMethod]
    [DataRow(1023, 160, 0)]
    [DataRow(1024, 159, 0)]
    [DataRow(1024, 160, 1)]
    [DataRow(2048, 160, 1)]
    [DataRow(2048, 224, 2)]
    [DataRow(2048, 256, 2)]
    [DataRow(3072, 256, 3)]
    public void OfPublicKeyInfo_DsaKey_IsTheWeakerOfItsPrimeAndItsSubgroup(int primeBits, int subgroupBits, int expected)
    {
        var info = PublicKeyInfo("1.2.840.10040.4.1", writer =>
        {
            using (writer.PushSequence())
            {
                writer.WriteInteger(OddNumberOf(primeBits));
                writer.WriteInteger(OddNumberOf(subgroupBits));
                writer.WriteInteger(2);
            }
        });

        Assert.AreEqual(expected, CertificateSecurityLevel.OfPublicKeyInfo(info));
    }

    [TestMethod]
    [DataRow("1.3.132.0.28", 0, DisplayName = "secp128r1")]
    [DataRow("1.3.132.0.8", 1, DisplayName = "secp160r1")]
    [DataRow("1.2.840.10045.3.1.1", 1, DisplayName = "prime192v1")]
    [DataRow("1.3.132.0.33", 2, DisplayName = "secp224r1")]
    [DataRow("1.2.840.10045.3.1.4", 2, DisplayName = "prime239v1")]
    [DataRow("1.2.840.10045.3.1.7", 3, DisplayName = "prime256v1")]
    [DataRow("1.3.132.0.10", 3, DisplayName = "secp256k1")]
    [DataRow("1.3.36.3.3.2.8.1.1.9", 3, DisplayName = "brainpoolP320r1")]
    [DataRow("1.3.132.0.34", 4, DisplayName = "secp384r1")]
    [DataRow("1.3.36.3.3.2.8.1.1.13", 5, DisplayName = "brainpoolP512r1")]
    [DataRow("1.3.132.0.35", 5, DisplayName = "secp521r1")]
    [DataRow("1.2.3.4", 0, DisplayName = "a curve OpenSSL does not have")]
    public void OfPublicKeyInfo_NamedCurve_IsHalfItsOrder(string curve, int expected)
    {
        var info = PublicKeyInfo("1.2.840.10045.2.1", writer => writer.WriteObjectIdentifier(curve));

        Assert.AreEqual(expected, CertificateSecurityLevel.OfPublicKeyInfo(info));
    }

    [TestMethod]
    [DataRow(192, 1)]
    [DataRow(256, 3)]
    public void OfPublicKeyInfo_ExplicitCurveParameters_IsHalfTheirOrder(int orderBits, int expected)
    {
        var info = PublicKeyInfo("1.2.840.10045.2.1", writer =>
        {
            using (writer.PushSequence())
            {
                writer.WriteInteger(1);
                writer.WriteNull();
                writer.WriteNull();
                writer.WriteOctetString([4]);
                writer.WriteInteger(OddNumberOf(orderBits));
            }
        });

        Assert.AreEqual(expected, CertificateSecurityLevel.OfPublicKeyInfo(info));
    }

    [TestMethod]
    [DataRow("1.3.101.112", 3, DisplayName = "Ed25519")]
    [DataRow("1.3.101.113", 4, DisplayName = "Ed448")]
    [DataRow("2.16.840.1.101.3.4.3.17", 3, DisplayName = "ML-DSA-44")]
    [DataRow("2.16.840.1.101.3.4.3.18", 4, DisplayName = "ML-DSA-65")]
    [DataRow("2.16.840.1.101.3.4.3.19", 5, DisplayName = "ML-DSA-87")]
    [DataRow("2.16.840.1.101.3.4.3.20", 3, DisplayName = "SLH-DSA-SHA2-128s")]
    [DataRow("2.16.840.1.101.3.4.3.24", 5, DisplayName = "SLH-DSA-SHA2-256s")]
    [DataRow("1.2.3.4", 0, DisplayName = "an algorithm OpenSSL does not have")]
    public void OfKeyAndSignature_AlgorithmNamingBoth_ReachTheSameLevel(string algorithm, int expected)
    {
        Assert.AreEqual(expected, CertificateSecurityLevel.OfPublicKeyInfo(PublicKeyInfo(algorithm, _ => { })));
        Assert.AreEqual(expected, CertificateSecurityLevel.OfSignatureAlgorithm(AlgorithmIdentifier(algorithm, _ => { })));
    }

    [TestMethod]
    [DataRow("1.2.840.113549.1.1.4", 0, DisplayName = "md5WithRSAEncryption")]
    [DataRow("1.2.840.113549.1.1.5", 0, DisplayName = "sha1WithRSAEncryption")]
    [DataRow("1.2.840.10045.4.1", 0, DisplayName = "ecdsa-with-SHA1")]
    [DataRow("1.3.36.3.3.1.2", 1, DisplayName = "ripemd160WithRSA")]
    [DataRow("1.2.840.113549.1.1.14", 2, DisplayName = "sha224WithRSAEncryption")]
    [DataRow("1.2.840.113549.1.1.11", 3, DisplayName = "sha256WithRSAEncryption")]
    [DataRow("1.2.840.10045.4.3.3", 4, DisplayName = "ecdsa-with-SHA384")]
    [DataRow("1.2.840.10045.4.3.4", 5, DisplayName = "ecdsa-with-SHA512")]
    [DataRow("2.16.840.1.101.3.4.3.14", 3, DisplayName = "RSA-SHA3-256")]
    public void OfSignatureAlgorithm_DigestSignature_IsHalfTheDigest(string algorithm, int expected) =>
        Assert.AreEqual(expected, CertificateSecurityLevel.OfSignatureAlgorithm(AlgorithmIdentifier(algorithm, writer => writer.WriteNull())));

    [TestMethod]
    [DataRow("1.3.14.3.2.26", 0, DisplayName = "SHA-1")]
    [DataRow("2.16.840.1.101.3.4.2.4", 2, DisplayName = "SHA-224")]
    [DataRow(Sha256, 3, DisplayName = "SHA-256")]
    [DataRow("2.16.840.1.101.3.4.2.6", 3, DisplayName = "SHA-512/256")]
    [DataRow("2.16.840.1.101.3.4.2.3", 5, DisplayName = "SHA-512")]
    public void OfSignatureAlgorithm_RsaPssNamingItsDigest_IsHalfTheDigest(string digest, int expected)
    {
        var algorithm = PssAlgorithmIdentifier(number: 0, digest);

        Assert.AreEqual(expected, CertificateSecurityLevel.OfSignatureAlgorithm(algorithm));
    }

    [TestMethod]
    public void OfSignatureAlgorithm_RsaPssNamingNoDigest_IsSha1s()
    {
        var empty = AlgorithmIdentifier(RsassaPss, writer => writer.PushSequence().Dispose());
        var onlyTheMaskGeneration = PssAlgorithmIdentifier(number: 1, Sha256);

        Assert.AreEqual(0, CertificateSecurityLevel.OfSignatureAlgorithm(empty));
        Assert.AreEqual(0, CertificateSecurityLevel.OfSignatureAlgorithm(onlyTheMaskGeneration));
    }

    [TestMethod]
    public void OfKeyAndSignature_ThatDoNotDecode_ReachNoLevel()
    {
        Assert.AreEqual(0, CertificateSecurityLevel.OfPublicKeyInfo(PublicKeyInfo("1.2.840.10045.2.1", _ => { })));
        Assert.AreEqual(0, CertificateSecurityLevel.OfSignatureAlgorithm(AlgorithmIdentifier(RsassaPss, _ => { })));
    }

    [TestMethod]
    public void OfKeyAndOfSignature_Certificate_ReadItsOwnKeyAndSignature()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=level.test", key, HashAlgorithmName.SHA384, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        Assert.AreEqual(2, CertificateSecurityLevel.OfKey(certificate));
        Assert.AreEqual(4, CertificateSecurityLevel.OfSignature(certificate));
    }

    private static BigInteger OddNumberOf(int bits) => (BigInteger.One << (bits - 1)) + 1;

    private static byte[] RsaPublicKeyInfo(string algorithm, int modulusBits)
    {
        var key = new AsnWriter(AsnEncodingRules.DER);
        using (key.PushSequence())
        {
            key.WriteInteger(OddNumberOf(modulusBits));
            key.WriteInteger(65537);
        }

        return PublicKeyInfo(algorithm, writer => writer.WriteNull(), key.Encode());
    }

    private static byte[] PublicKeyInfo(string algorithm, Action<AsnWriter> writeParameters, byte[]? key = null)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteEncodedValue(AlgorithmIdentifier(algorithm, writeParameters));
            writer.WriteBitString(key ?? [4]);
        }

        return writer.Encode();
    }

    private static byte[] AlgorithmIdentifier(string algorithm, Action<AsnWriter> writeParameters)
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(algorithm);
            writeParameters(writer);
        }

        return writer.Encode();
    }

    // RSASSA-PSS-params holding one field, [number] EXPLICIT AlgorithmIdentifier.
    private static byte[] PssAlgorithmIdentifier(int number, string algorithm) =>
        AlgorithmIdentifier(RsassaPss, writer =>
        {
            using (writer.PushSequence())
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, number, isConstructed: true)))
            {
                writer.WriteEncodedValue(AlgorithmIdentifier(algorithm, _ => { }));
            }
        });
}
