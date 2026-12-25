using System.Security.Cryptography;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class NamedSha2DigestTests
{
    [TestMethod]
    [DataRow("SHA2_256", "SHA256")]
    [DataRow("sha256", "SHA256")]
    [DataRow("SHA2_384", "SHA384")]
    [DataRow("sha384", "SHA384")]
    [DataRow("SHA2_512", "SHA512")]
    [DataRow("sha512", "SHA512")]
    public void IsOf_EitherSpellingOfASha2Hash_ComparesThatDigest(string algorithm, string hash)
    {
        var digest = CryptographicOperations.HashData(new HashAlgorithmName(hash), "data"u8);

        Assert.IsTrue(NamedSha2Digest.IsOf(algorithm, digest, "data"u8));
        Assert.IsFalse(NamedSha2Digest.IsOf(algorithm, digest, "other"u8));
        Assert.IsFalse(NamedSha2Digest.IsOf(algorithm, digest.AsSpan(1), "data"u8));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("sha1")]
    [DataRow("SHA3_256")]
    public void IsOf_AnotherHash_IsFalse(string? algorithm)
    {
        Assert.IsNull(NamedSha2Digest.HashNamed(algorithm));
        Assert.IsFalse(NamedSha2Digest.IsOf(algorithm, [], []));
    }
}
