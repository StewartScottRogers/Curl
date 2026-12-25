using System.Security.Cryptography;
using Curl.Cryptography;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class TransparencyLogKeyTests
{
    private static readonly byte[] Data = [1, 2, 3];

    [TestMethod]
    [DataRow("1.2.840.10045.3.1.7", "SHA256")]
    [DataRow("1.3.132.0.34", "SHA384")]
    [DataRow("1.3.132.0.35", "SHA512")]
    public void Verifies_AnEcdsaKey_WithTheHashOfItsCurve_SigstoreAlgorithmRegistry(string curve, string hash)
    {
        using var key = ECDsa.Create(ECCurve.CreateFromValue(curve));
        TransparencyLogKey log = new([], key.ExportSubjectPublicKeyInfo(), ValidityPeriod.Always, "log");
        var otherHash = hash == "SHA256" ? HashAlgorithmName.SHA384 : HashAlgorithmName.SHA256;

        Assert.IsTrue(log.Verifies(Data, key.SignData(Data, new HashAlgorithmName(hash), DSASignatureFormat.Rfc3279DerSequence)));
        Assert.IsFalse(log.Verifies(Data, key.SignData(Data, otherHash, DSASignatureFormat.Rfc3279DerSequence)));
        CollectionAssert.AreEqual(SHA256.HashData(log.PublicKey)[..4], log.CheckpointKeyId);
    }

    [TestMethod]
    public void Verifies_AnEd25519Key_OnlyItsOwnSignature()
    {
        var publicKey = new byte[Ed25519.PublicKeySize];
        var signature = new byte[Ed25519.SignatureSize];
        Ed25519.ComputePublicKey(new byte[Ed25519.PrivateKeySize], publicKey);
        Ed25519.Sign(new byte[Ed25519.PrivateKeySize], Data, signature);
        TransparencyLogKey log = new([], [.. Convert.FromHexString("302a300506032b6570032100"), .. publicKey], ValidityPeriod.Always, "log");

        Assert.IsTrue(log.Verifies(Data, signature));
        Assert.IsFalse(log.Verifies([1], signature));
        Assert.IsFalse(log.Verifies(Data, []));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("302a300506032b656e0321000000000000000000000000000000000000000000000000000000000000000000", DisplayName = "an X25519 key")]
    public void Verifies_AKeyOfAnotherKind_IsFalse(string publicKey)
    {
        TransparencyLogKey log = new([], Convert.FromHexString(publicKey), ValidityPeriod.Always, "log");

        Assert.IsFalse(log.Verifies(Data, new byte[64]));
    }

    [TestMethod]
    public void Verifies_AnRsaKey_IsFalse()
    {
        using var key = RSA.Create(2048);

        Assert.IsFalse(new TransparencyLogKey([], key.ExportSubjectPublicKeyInfo(), ValidityPeriod.Always, "log").Verifies(Data, key.SignData(Data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));
    }

    [TestMethod]
    public void Verifies_AnEcdsaKeyOfAnUnregisteredSize_IsFalse()
    {
        // brainpoolP512r1's size; a stand-in, as not every platform's cryptography knows the curve.
        using UnregisteredSizeKey key = new();

        Assert.IsFalse(EcdsaSignature.Verifies(key, Data, []));
    }

    private sealed class UnregisteredSizeKey : ECDsa
    {
        public override int KeySize => 512;

        public override byte[] SignHash(byte[] hash) => throw new NotSupportedException();

        public override bool VerifyHash(byte[] hash, byte[] signature) => throw new NotSupportedException();
    }
}
