namespace Curl.Cryptography;

/// <summary>Pins <see cref="Ed25519.VerifyPrehashed" /> (Ed25519ph) to RFC 8032 section 7.3's published vector.</summary>
[TestClass]
public sealed class Ed25519PrehashedTests
{
    private static readonly byte[] PrivateKey = Convert.FromHexString("833fe62409237b9d62ec77587520911e9a759cec1d19755b7da901b96dca3d42");

    private static readonly byte[] PublicKey = Convert.FromHexString("ec172b93ad5e563bf4932c70e1245034c35467ef2efd4d64ebf819683467e2bf");

    private static readonly byte[] Signature = Convert.FromHexString(
        "98a70222f0b8121aa9d30f813d683f809e462b469c7ff87639499bb94e6dae4131f85042463c2a355a2003d062adf5aaa10b8c61e636062aaad11c2a26083406");

    [TestMethod]
    public void VerifyPrehashed_Rfc8032Section73Vector_IsTrue() =>
        Assert.IsTrue(Ed25519.VerifyPrehashed(PublicKey, "abc"u8, Signature));

    [TestMethod]
    public void VerifyPrehashed_AnotherMessage_IsFalse() =>
        Assert.IsFalse(Ed25519.VerifyPrehashed(PublicKey, "abd"u8, Signature));

    [TestMethod]
    [DataRow(0, DisplayName = "R, first bit")]
    [DataRow(255, DisplayName = "R, last bit")]
    [DataRow(256, DisplayName = "S, first bit")]
    [DataRow(511, DisplayName = "S, last bit")]
    public void VerifyPrehashed_SignatureBitFlipped_IsFalse(int bit)
    {
        byte[] altered = [.. Signature];
        altered[bit / 8] ^= (byte)(1 << (bit % 8));

        Assert.IsFalse(Ed25519.VerifyPrehashed(PublicKey, "abc"u8, altered));
    }

    [TestMethod]
    public void VerifyPrehashed_AnotherKey_IsFalse()
    {
        // RFC 8032 section 7.1, TEST 1's key.
        var otherKey = Convert.FromHexString("d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a");

        Assert.IsFalse(Ed25519.VerifyPrehashed(otherKey, "abc"u8, Signature));
    }

    [TestMethod]
    public void VerifyPrehashed_AnEd25519SignatureOverTheMessageOrItsHash_IsFalse()
    {
        var signature = new byte[Ed25519.SignatureSize];
        Ed25519.Sign(PrivateKey, "abc"u8, signature);
        Assert.IsFalse(Ed25519.VerifyPrehashed(PublicKey, "abc"u8, signature), "over the message");

        Ed25519.Sign(PrivateKey, System.Security.Cryptography.SHA512.HashData("abc"u8), signature);
        Assert.IsFalse(Ed25519.VerifyPrehashed(PublicKey, "abc"u8, signature), "over the message's hash");
    }

    [TestMethod]
    public void Verify_AnEd25519phSignature_IsFalse()
    {
        Assert.IsFalse(Ed25519.Verify(PublicKey, "abc"u8, Signature), "over the message");
        Assert.IsFalse(Ed25519.Verify(PublicKey, System.Security.Cryptography.SHA512.HashData("abc"u8), Signature), "over the message's hash");
    }

    [TestMethod]
    [DataRow(31, 64)]
    [DataRow(32, 65)]
    public void VerifyPrehashed_WrongLength_Throws(int publicKeyLength, int signatureLength) =>
        Assert.ThrowsExactly<ArgumentException>(() => Ed25519.VerifyPrehashed(new byte[publicKeyLength], [], new byte[signatureLength]));
}
