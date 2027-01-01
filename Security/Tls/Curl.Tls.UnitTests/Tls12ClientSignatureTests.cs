using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>What a client key signs of TLS 1.2's schemes for a caller that runs its own handshake, such as DTLS 1.2's (ADR-2054).</summary>
[TestClass]
public sealed class Tls12ClientSignatureTests
{
    private static readonly byte[] Content = "handshake messages"u8.ToArray();

    [TestMethod]
    public void SignTls12_AnRsaKeyWithPkcs1_SignsWhatTls13Refuses()
    {
        using RSA rsa = RSA.Create(2048);
        RsaTlsSigningKey key = new(rsa);

        Assert.IsTrue(key.CanSignTls12(TlsSignatureScheme.RsaPkcs1Sha256));
        Assert.IsTrue(rsa.VerifyData(Content, key.SignTls12(TlsSignatureScheme.RsaPkcs1Sha256, Content), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [TestMethod]
    [DataRow(TlsSignatureScheme.EcdsaSecp256r1Sha256)]
    [DataRow((ushort)0xFEFE)]
    public void SignTls12_ASchemeThatDoesNotFitTheKey_Throws(ushort scheme)
    {
        using RSA rsa = RSA.Create(2048);
        RsaTlsSigningKey key = new(rsa);

        Assert.IsFalse(key.CanSignTls12(scheme));
        Assert.ThrowsExactly<ArgumentException>(() => key.SignTls12(scheme, Content));
    }

    [TestMethod]
    public void CanSignTls12_APssKeyThatAsksForALongerSaltThanTlsSignsWith_IsFalse()
    {
        using RSA rsa = RSA.Create(2048);

        Assert.IsTrue(new RsaTlsSigningKey(rsa, certifiedAsPss: true, new RsaPssKeyRestriction(HashAlgorithmName.SHA256, HashAlgorithmName.SHA256, 32)).CanSignTls12(TlsSignatureScheme.RsaPssPssSha256));
        Assert.IsFalse(new RsaTlsSigningKey(rsa, certifiedAsPss: true, new RsaPssKeyRestriction(HashAlgorithmName.SHA256, HashAlgorithmName.SHA256, 33)).CanSignTls12(TlsSignatureScheme.RsaPssPssSha256));
    }
}
