using System.Security.Cryptography;
using System.Text;
using Curl.Cryptography;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class ManagedKeyTests
{
    private static readonly byte[] Data = Encoding.ASCII.GetBytes("signed bytes");

    [TestMethod]
    [DataRow("nistP256", "SHA256")]
    [DataRow("nistP384", "SHA384")]
    [DataRow("nistP521", "SHA512")]
    public void Verifies_AnEcdsaKey_WithItsCurvesHash_SigstoreAlgorithmRegistry(string curve, string hash)
    {
        using var ecdsa = ECDsa.Create(ECCurve.CreateFromFriendlyName(curve));
        var key = ManagedKey.Parse(ecdsa.ExportSubjectPublicKeyInfoPem())!;
        var signature = ecdsa.SignData(Data, new HashAlgorithmName(hash), DSASignatureFormat.Rfc3279DerSequence);

        Assert.IsTrue(key.Verifies(Data, signature));
        Assert.IsFalse(key.Verifies([1], signature));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "PKCS #1 v1.5")]
    [DataRow(true, DisplayName = "PSS")]
    public void Verifies_AnRsaKey_Sha256Only_SigstoreAlgorithmRegistry(bool pss)
    {
        using var rsa = RSA.Create(2048);
        using var other = RSA.Create(2048);
        var padding = pss ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1;
        var key = ManagedKey.Parse(rsa.ExportSubjectPublicKeyInfoPem())!;
        var signature = rsa.SignData(Data, HashAlgorithmName.SHA256, padding);

        Assert.IsTrue(key.Verifies(Data, signature));
        Assert.IsFalse(key.Verifies([1], signature), "other bytes");
        Assert.IsFalse(key.Verifies(Data, other.SignData(Data, HashAlgorithmName.SHA256, padding)), "another key");
        Assert.IsFalse(key.Verifies(Data, rsa.SignData(Data, HashAlgorithmName.SHA512, padding)), "another hash");
        signature[100] ^= 1;
        Assert.IsFalse(key.Verifies(Data, signature), "an altered signature");
        Assert.IsFalse(key.Verifies(Data, signature[..255]), "a short signature");
    }

    [TestMethod]
    public void Verifies_AnRsaPssSignatureWithTheLongestSalt_AsSigstoreSigns()
    {
        // Wycheproof rsa_pss_2048_sha256_mgf1_32_test.json, tcId 72, "s_len changed to 222": the longest salt a 2048-bit key admits.
        var key = new ManagedKey(Convert.FromHexString(
            "30820122300d06092a864886f70d01010105000382010f003082010a0282010100a2b451a07d0aa5f96e455671513550514a8a5b462ebef717094fa1" +
            "fee82224e637f9746d3f7cafd31878d80325b6ef5a1700f65903b469429e89d6eac8845097b5ab393189db92512ed8a7711a1253facd20f79c15e824" +
            "7f3d3e42e46e48c98e254a2fe9765313a03eff8f17e1a029397a1fa26a8dce26f490ed81299615d9814c22da610428e09c7d9658594266f5c021d0fc" +
            "eca08d945a12be82de4d1ece6b4c03145b5d3495d4ed5411eb878daf05fd7afc3e09ada0f1126422f590975a1969816f48698bcbba1b4d9cae79d460" +
            "d8f9f85e7975005d9bc22c4e5ac0f7c1a45d12569a62807d3b9a02e5a530e773066f453d1f5b4c2e9cf7820283f742b9d50203010001"));
        var signature = Convert.FromHexString(
            "09a166092799e0dcc9b4e758223012162cc0d8560b77833412c1bd37c8b0ee5260fd79e25a5dd1fa6a78134b26c85b4643f8992a933990f1505d0309" +
            "bdea2bc41418e32f9966163730d805fa688e93f3aa5a8f01dc1095556b612218932ee15f72cb6033d3cdfb44d67fe53abf255180a521f7d5392c3b0e" +
            "a864c4daed26ce9003f1b62cfa8333ca201a5ab3b78958a4b706a45763152e2b7b7006991ea80a7f06aa1b7ed23e72a9ea0f4d987588189124647318" +
            "bee2a7f0a420a21d5c7763b50d2f1ffc6a3d692c840fe6004707a9990c29bb0e069b03702a8d25f4d4f54b9568a7ff96d078d9c2ad9b51b625b96889" +
            "3c66b92d96031d4a10a95b98bbcdeaeb");

        Assert.IsTrue(key.Verifies(Convert.FromHexString("313233343030"), signature));
        Assert.IsFalse(key.Verifies(Data, signature));
    }

    [TestMethod]
    public void Verifies_AnEd25519Key_Ed25519phToo_Rfc8032Section73()
    {
        var key = ManagedKey.Parse(Pem(Convert.FromHexString("302a300506032b6570032100ec172b93ad5e563bf4932c70e1245034c35467ef2efd4d64ebf819683467e2bf")))!;
        var signature = Convert.FromHexString(
            "98a70222f0b8121aa9d30f813d683f809e462b469c7ff87639499bb94e6dae4131f85042463c2a355a2003d062adf5aaa10b8c61e636062aaad11c2a26083406");

        Assert.IsTrue(key.Verifies("abc"u8, signature));
        Assert.IsFalse(key.Verifies("abd"u8, signature), "other bytes");
        signature[0] ^= 1;
        Assert.IsFalse(key.Verifies("abc"u8, signature), "an altered signature");
    }

    [TestMethod]
    public void Verifies_AnEd25519Key_Rfc8032()
    {
        var privateKey = new byte[32];
        var publicKey = new byte[32];
        var signature = new byte[64];
        Ed25519.GeneratePrivateKey(privateKey);
        Ed25519.ComputePublicKey(privateKey, publicKey);
        Ed25519.Sign(privateKey, Data, signature);
        var key = ManagedKey.Parse(Pem([.. Convert.FromHexString("302a300506032b6570032100"), .. publicKey]))!;

        Assert.IsTrue(key.Verifies(Data, signature));
        Assert.IsFalse(key.Verifies([1], signature));
        Assert.IsFalse(key.Verifies(Data, signature[..63]));
    }

    [TestMethod]
    public void Parse_NotASupportedPublicKey_GivesNone()
    {
        using var small = RSA.Create(1024);
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        Assert.IsNull(ManagedKey.Parse("not PEM"));
        Assert.IsNull(ManagedKey.Parse(ecdsa.ExportPkcs8PrivateKeyPem()), "a private key");
        Assert.IsNull(ManagedKey.Parse(small.ExportSubjectPublicKeyInfoPem()), "an RSA key under 2048 bits");
        Assert.IsNull(ManagedKey.Parse(Pem([1, 2, 3])), "no key at all");
    }

    private static string Pem(byte[] der) => PemEncoding.WriteString("PUBLIC KEY", der);
}
