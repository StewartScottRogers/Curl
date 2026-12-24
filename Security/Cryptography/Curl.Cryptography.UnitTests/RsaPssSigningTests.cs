using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// Pins <see cref="RsaPssSigning" /> against PKCS #1 v2.1's published RSA-PSS vectors (<c>pss-vect.txt</c>, Examples 1.1
/// and 2.1, the keys of <see cref="RsaCrtPrivateKeyTests" />), against signatures OpenSSL 3.5.5 made with the first of those
/// keys (<c>openssl dgst -sign -sigopt rsa_padding_mode:pss -sigopt rsa_mgf1_md:...</c>), remade from the salt each one
/// holds, and against the base class library's verification.
/// </summary>
[TestClass]
public sealed class RsaPssSigningTests
{
    // SHA-256, MGF1 over SHA-1, a 32-byte salt.
    private const string Sha1MaskSignature =
        "0fd5b320816515a8b9b57dc2d6d4780093c732f3a7b5c03b709e87613b41c9b40637d9c3b278d415d7c028057c153853ad55593e95546754c931741105820284"
        + "c6638f833d920f1d2d090580870dcc7224948bd5806ef149e0830c6554158acf9698308c9cd325e5eb4eb096bbb614f5e65e753627b233532d9b384d5cd0cb1d";

    // SHA-256, MGF1 over SHA-224, a 32-byte salt.
    private const string Sha224MaskSignature =
        "1c464777ddab48fdbb92a0ff799808a924bca74d4215c05b6609a19973686bd3e8b09f30013bce6e17da4e0a9acfa2535588c93b8ef2d684a3a457a9caf71619"
        + "d08b8e57844f5461d738096e334a274ba874249e9dbd68b1ff4f919dab4eebaa1e578ca0d83ae2151f51096ae7fcb1fa261b3c6d9b6eed1bd78aca76d7e399c2";

    // SHA-384, MGF1 over SHA-512, a 48-byte salt.
    private const string Sha512MaskSignature =
        "6ee7cda120860f89073f6be5a4843900507159df063560c549369ecf15b0b77361cd72b6e6592837f7fe402f1ae9d095889dfa450c341441b340d1b1aeb98f5a"
        + "2ba2ebae3c3283a92068b4422086d50eab68461a0c8eccb8cdcdf70b45f13f0a9c97fae9939755d8964aca4475cc316e7042c874c972906aa908024a5363fe0e";

    // SHA-256, MGF1 over SHA-512/256, a 32-byte salt (OpenSSL 3.5.9).
    private const string Sha512T256MaskSignature =
        "39dedcdaaf200a84a33a9d2eb4ec3eb8922df1ea9ef47979edc0b92066cb77b278de83fe83eda484c9baae63a7ef2d10c203b21ab074be7feccbfeafea6c3083"
        + "65ce50e8e662c01b489f0efa79d5ed02abe5201e26e5fd6229f1fc5e8be271d5ebe33d23bb1bd93717f67e07b06540b50c594ae8397c59fd7d7ad96695ed0dbc";

    // SHA-384, MGF1 over SHA-512/224, a 48-byte salt (OpenSSL 3.5.9).
    private const string Sha512T224MaskSignature =
        "780e2302dd7ddf2ac81bfeb821dd03b12064782be9e74a60569c115460f2c27549c8f291860909d5e07cf471f5702059f8b879a4e63dcd6bc608f849877b16c0"
        + "60b336c211220a3b441c85b1bd6a5cd4ace21637e92ef5eaf3601fa3672e3609d8d510728f037d8f1ed5d09f3e5b5d705b2f280ea7f3cd25c809995c62b20e9f";

    private const string Example1Message =
        "cdc87da223d786df3b45e0bbbc721326d1ee2af806cc315475cc6f0d9c66e1b62371d45ce2392e1ac92844c310102f156a0d8d52c1f4c40ba3aa65095786cb76"
        + "9757a6563ba958fed0bcc984e8b517a3d5f515b23b8a41e74aa867693f90dfb061a6e86dfaaee64472c00e5f20945729cbebe77f06ce78e08f4098fba41f9d61"
        + "93c0317e8b60d4b6084acb42d29e3808a3bc372d85e331170fcbf7cc72d0b71c296648b3a4d10f416295d0807aa625cab2744fd9ea8fd223c42537029828bd16"
        + "be02546f130fd2e33b936d2676e08aed1b73318b750a0167d0";

    private const string Example2Message =
        "daba032066263faedb659848115278a52c44faa3a76f37515ed336321072c40a9d9b53bc05014078adf520875146aae70ff060226dcb7b1f1fc27e9360";

    private static readonly byte[] Message = "Curl RSASSA-PSS vector"u8.ToArray();

    [TestMethod]
    [DataRow(1, Example1Message, "dee959c7e06411361420ff80185ed57f3e6776af", RsaCrtPrivateKeyTests.Example1Signature, DisplayName = "pss-vect Example 1.1, 1024 bits")]
    [DataRow(2, Example2Message, "57bf160bcb02bb1dc7280cf0458530b7d2832ff7", RsaCrtPrivateKeyTests.Example2Signature, DisplayName = "pss-vect Example 2.1, 1025 bits")]
    public void Sign_APublishedMessageAndSalt_GivesThePublishedSignature(int example, string message, string salt, string expected)
    {
        using RsaCrtPrivateKey key = new(example == 1 ? RsaCrtPrivateKeyTests.Example1 : RsaCrtPrivateKeyTests.Example2);
        byte[] signature = new byte[key.ModulusLength];

        RsaPssSigning.Sign(key, Convert.FromHexString(message), HashAlgorithmName.SHA1, HashAlgorithmName.SHA1, Convert.FromHexString(salt), signature);

        Assert.AreEqual(expected, Convert.ToHexStringLower(signature));
    }

    [TestMethod]
    [DataRow(Sha1MaskSignature, "SHA256", "SHA1", 32)]
    [DataRow(Sha224MaskSignature, "SHA256", "SHA224", 32)]
    [DataRow(Sha512MaskSignature, "SHA384", "SHA512", 48)]
    [DataRow(Sha512T256MaskSignature, "SHA256", "SHA512/256", 32)]
    [DataRow(Sha512T224MaskSignature, "SHA384", "SHA512/224", 48)]
    public void Sign_WithTheSaltOfAnOpenSslSignature_GivesThatSignature(string expected, string hash, string maskHash, int saltLength)
    {
        RSAParameters parameters = RsaCrtPrivateKeyTests.Example1;
        byte[] signature = Convert.FromHexString(expected);
        Assert.IsTrue(RsaPssVerification.Verify(parameters, Message, signature, new(hash), new(maskHash), saltLength), "OpenSSL's signature");
        using RsaCrtPrivateKey key = new(parameters);
        byte[] remade = new byte[key.ModulusLength];

        RsaPssSigning.Sign(key, Message, new(hash), new(maskHash), SaltOf(parameters, signature, new(hash), new(maskHash), saltLength), remade);

        Assert.AreEqual(expected, Convert.ToHexStringLower(remade));
    }

    [TestMethod]
    [DataRow("SHA256", 32)]
    [DataRow("SHA384", 48)]
    [DataRow("SHA512", 64)]
    public void Sign_WithARandomSalt_MakesADifferentSignatureEachTimeThatTheBaseClassLibraryVerifies(string hash, int saltLength)
    {
        using RSA rsa = RSA.Create(2048);
        using RsaCrtPrivateKey key = new(rsa.ExportParameters(includePrivateParameters: true));
        byte[] first = new byte[key.ModulusLength];
        byte[] second = new byte[key.ModulusLength];

        RsaPssSigning.Sign(key, Message, new(hash), new(hash), saltLength, first);
        RsaPssSigning.Sign(key, Message, new(hash), new(hash), saltLength, second);

        Assert.IsTrue(rsa.VerifyData(Message, first, new(hash), RSASignaturePadding.Pss));
        Assert.IsTrue(rsa.VerifyData(Message, second, new(hash), RSASignaturePadding.Pss));
        CollectionAssert.AreNotEqual(first, second);
    }

    // 128 bytes hold SHA-512's 64, two more and a salt of at most 62.
    [TestMethod]
    public void Sign_WithASaltTheModulusCannotHold_ThrowsCryptographicExceptionAndWritesNothing()
    {
        using RsaCrtPrivateKey key = new(RsaCrtPrivateKeyTests.Example1);
        byte[] signature = new byte[key.ModulusLength];

        Assert.ThrowsExactly<CryptographicException>(() => RsaPssSigning.Sign(key, Message, HashAlgorithmName.SHA512, HashAlgorithmName.SHA1, 63, signature));

        Assert.IsTrue(signature.All(value => value == 0));
        RsaPssSigning.Sign(key, Message, HashAlgorithmName.SHA512, HashAlgorithmName.SHA1, 62, signature);
        Assert.IsTrue(RsaPssVerification.Verify(RsaCrtPrivateKeyTests.Example1, Message, signature, HashAlgorithmName.SHA512, HashAlgorithmName.SHA1, 62));
    }

    [TestMethod]
    public void Sign_WithANegativeSaltLengthOrNoKeyOrAShortDestination_IsRefused()
    {
        using RsaCrtPrivateKey key = new(RsaCrtPrivateKeyTests.Example1);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => RsaPssSigning.Sign(key, Message, HashAlgorithmName.SHA256, HashAlgorithmName.SHA1, -1, new byte[128]));
        Assert.ThrowsExactly<ArgumentNullException>(() => RsaPssSigning.Sign(null!, Message, HashAlgorithmName.SHA256, HashAlgorithmName.SHA1, 32, new byte[128]));
        Assert.ThrowsExactly<ArgumentException>(() => RsaPssSigning.Sign(key, Message, HashAlgorithmName.SHA256, HashAlgorithmName.SHA1, 32, new byte[127]));
    }

    // The salt is the end of the encoding's masked block, once the mask its hash seeds is taken off.
    private static byte[] SaltOf(RSAParameters publicKey, byte[] signature, HashAlgorithmName hash, HashAlgorithmName maskHash, int saltLength)
    {
        byte[] encoded = RsaCrtPrivateKeyTests.ApplyPublicExponent(publicKey, signature);
        int hashLength = DsaSignature.HashData([], hash).Length;
        byte[] block = encoded[..^(hashLength + 1)];
        RsaPssVerification.ApplyMgf1Mask(block, encoded.AsSpan(block.Length, hashLength), maskHash);
        return block[^saltLength..];
    }
}
