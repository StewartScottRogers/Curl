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
    public void Verifies_AnRsaKey_Pkcs1Sha256Only_AsCosignDoes()
    {
        using var rsa = RSA.Create(2048);
        var key = ManagedKey.Parse(rsa.ExportSubjectPublicKeyInfoPem())!;

        Assert.IsTrue(key.Verifies(Data, rsa.SignData(Data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
        Assert.IsFalse(key.Verifies([1], rsa.SignData(Data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
        Assert.IsFalse(key.Verifies(Data, rsa.SignData(Data, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)));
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
