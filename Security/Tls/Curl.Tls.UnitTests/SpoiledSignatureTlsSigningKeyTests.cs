using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>BL-7378: a key whose signatures the server must refuse.</summary>
[TestClass]
public sealed class SpoiledSignatureTlsSigningKeyTests
{
    private const ushort RsaPssRsaeSha256 = 0x0804;

    private const ushort EcdsaSecp256r1Sha256 = 0x0403;

    [TestMethod]
    public void Sign_GivesTheKeysSignatureWithItsLastByteFlipped()
    {
        using var rsa = RSA.Create(2048);
        SpoiledSignatureTlsSigningKey key = new(new RsaTlsSigningKey(rsa));
        byte[] content = [1, 2, 3];

        var signature = key.Sign(RsaPssRsaeSha256, content);

        Assert.IsFalse(rsa.VerifyData(content, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
        signature[^1] ^= 1;
        Assert.IsTrue(rsa.VerifyData(content, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss));
    }

    [TestMethod]
    public void CanSign_IsWhatTheKeyItSpoilsCanSign()
    {
        using var rsa = RSA.Create(2048);
        SpoiledSignatureTlsSigningKey key = new(new RsaTlsSigningKey(rsa));

        Assert.IsTrue(key.CanSign(RsaPssRsaeSha256));
        Assert.IsFalse(key.CanSign(EcdsaSecp256r1Sha256));
    }
}
