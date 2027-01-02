using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>Pins the key that signs through its owner, for a QUIC handshake a handler runs itself (ADR-2057).</summary>
[TestClass]
public sealed class RelayedTlsSigningKeyTests
{
    private static readonly byte[] Content = "content"u8.ToArray();

    [TestMethod]
    [DataRow(TlsSignatureScheme.EcdsaSecp256r1Sha256)]
    [DataRow(TlsSignatureScheme.RsaPssRsaeSha384)]
    [DataRow(TlsSignatureScheme.RsaPssPssSha384)]
    [DataRow(TlsSignatureScheme.Ed25519)]
    [DataRow(TlsSignatureScheme.MlDsa65)]
    public void Sign_ASchemeTheOwnerAccepts_AsksTheOwnerForThatScheme(ushort scheme)
    {
        RelayedTlsSigningKey key = new(asked => asked == scheme, (asked, content) => [(byte)(asked >> 8), (byte)asked, .. content]);

        Assert.IsTrue(key.CanSign(scheme));
        Assert.IsTrue(key.CanSignTls13(scheme));
        Assert.IsFalse(key.CanSign(TlsSignatureScheme.EcdsaSecp521r1Sha512));
        CollectionAssert.AreEqual((byte[])[(byte)(scheme >> 8), (byte)scheme, .. Content], key.Sign(scheme, Content));
    }

    [TestMethod]
    public void CanSignTls12_ASchemeTls13Lacks_IsFalse() =>
        Assert.IsFalse(new RelayedTlsSigningKey(_ => true, (_, content) => content).CanSignTls12(TlsSignatureScheme.RsaPkcs1Sha256));

    [TestMethod]
    public void CanSignTls13_APssKeyThatAsksForALongerSaltThanTlsSignsWithOrAnUnknownScheme_IsFalse()
    {
        using RSA rsa = RSA.Create(2048);

        Assert.IsTrue(new RsaTlsSigningKey(rsa, certifiedAsPss: true, new RsaPssKeyRestriction(HashAlgorithmName.SHA256, HashAlgorithmName.SHA256, 32)).CanSignTls13(TlsSignatureScheme.RsaPssPssSha256));
        Assert.IsFalse(new RsaTlsSigningKey(rsa, certifiedAsPss: true, new RsaPssKeyRestriction(HashAlgorithmName.SHA256, HashAlgorithmName.SHA256, 33)).CanSignTls13(TlsSignatureScheme.RsaPssPssSha256));
        Assert.IsFalse(new RsaTlsSigningKey(rsa).CanSignTls13(0xFEFE));
    }
}
