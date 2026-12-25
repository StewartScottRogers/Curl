using System.Security.Cryptography;
using Curl.Extension.Abstractions.CertificateTransparency;

namespace Curl.Extension.Abstractions.UnitTests.CertificateTransparency;

[TestClass]
public sealed class EmbeddedTimestampVerificationTests
{
    [TestMethod]
    public void HasTrustedTimestamp_Rfc6962Section3_2_OnlyWithTheTrustedLogsKeyAndTheIssuersKey()
    {
        using var chain = new CertificateTransparencyChain();
        using var other = new CertificateTransparencyChain();
        var leaf = chain.LeafWith(CertificateTransparencyChain.ListOf(chain.EcdsaTimestamp(CertificateTransparencyChain.Logged)));
        var logKey = chain.LogKey.ExportSubjectPublicKeyInfo();

        Assert.IsTrue(EmbeddedTimestampVerification.HasTrustedTimestamp(leaf, chain.IssuerPublicKey, _ => logKey));
        Assert.IsFalse(EmbeddedTimestampVerification.HasTrustedTimestamp(leaf, chain.IssuerPublicKey, _ => null), "a log that is not trusted");
        Assert.IsFalse(EmbeddedTimestampVerification.HasTrustedTimestamp(leaf, chain.IssuerPublicKey, _ => other.LogKey.ExportSubjectPublicKeyInfo()), "another log's key");
        Assert.IsFalse(EmbeddedTimestampVerification.HasTrustedTimestamp(leaf, other.IssuerPublicKey, _ => logKey), "another issuer");
        Assert.IsFalse(EmbeddedTimestampVerification.HasTrustedTimestamp(chain.LeafWithout(), chain.IssuerPublicKey, _ => logKey), "no SCT list");
        Assert.ThrowsExactly<ArgumentNullException>(() => EmbeddedTimestampVerification.HasTrustedTimestamp(leaf, chain.IssuerPublicKey, null!));
    }

    [TestMethod]
    public void HasTrustedTimestamp_Rfc6962Section3_2_RsaLogSignature_Verifies()
    {
        using var chain = new CertificateTransparencyChain();
        using var rsa = RSA.Create(2048);
        var rsaKey = rsa.ExportSubjectPublicKeyInfo();
        var timestamp = chain.Timestamp(data => rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), rsaKey, CertificateTransparencyChain.Logged, signatureAlgorithm: 1);

        Assert.IsTrue(EmbeddedTimestampVerification.HasTrustedTimestamp(chain.LeafWith(CertificateTransparencyChain.ListOf(timestamp)), chain.IssuerPublicKey, _ => rsaKey));
    }

    [TestMethod]
    public void HasTrustedTimestamp_Rfc9162Section8_1_2_AnUnknownVersionBesideACriticalList_IsSkipped()
    {
        using var chain = new CertificateTransparencyChain();
        var logKey = chain.LogKey.ExportSubjectPublicKeyInfo();
        var unknown = chain.Timestamp(_ => [1], logKey, CertificateTransparencyChain.Logged, version: 1);
        var leaf = chain.LeafWith(CertificateTransparencyChain.ListOf(unknown, chain.EcdsaTimestamp(CertificateTransparencyChain.Logged)), critical: true);

        Assert.IsTrue(EmbeddedTimestampVerification.HasTrustedTimestamp(leaf, chain.IssuerPublicKey, _ => logKey));
    }

    [TestMethod]
    public void SignatureVerifies_Rfc6962Section3_2_HashOtherThanSha256_IsFalse()
    {
        var timestamp = new SignedCertificateTimestamp(new byte[32], 0, Array.Empty<byte>(), 2, EmbeddedTimestampVerification.Ecdsa, Array.Empty<byte>());

        Assert.IsFalse(EmbeddedTimestampVerification.SignatureVerifies([], timestamp, []));
    }

    [TestMethod]
    public void SignatureVerifies_Rfc6962Section3_2_SignatureAlgorithmOtherThanRsaOrEcdsa_IsFalse()
    {
        var timestamp = new SignedCertificateTimestamp(new byte[32], 0, Array.Empty<byte>(), EmbeddedTimestampVerification.Sha256, 2, Array.Empty<byte>());

        Assert.IsFalse(EmbeddedTimestampVerification.SignatureVerifies([], timestamp, []));
    }

    [TestMethod]
    public void SignatureVerifies_LogKeyOfAnotherAlgorithm_IsFalse()
    {
        using var rsa = RSA.Create(2048);
        var timestamp = new SignedCertificateTimestamp(new byte[32], 0, Array.Empty<byte>(), EmbeddedTimestampVerification.Sha256, EmbeddedTimestampVerification.Ecdsa, new byte[] { 1 });

        Assert.IsFalse(EmbeddedTimestampVerification.SignatureVerifies(rsa.ExportSubjectPublicKeyInfo(), timestamp, [1, 2]));
    }
}
