using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// Pins <see cref="Pkcs12KeyDerivation" /> against the PKCS#12 key derivation test vectors Dr Stephen Henson published for
/// OpenSSL ("Test Vectors for PKCS#12", passwords <c>smeg</c> and <c>queeg</c>), which Bouncy Castle's tests carry too.
/// </summary>
[TestClass]
public sealed class Pkcs12KeyDerivationTests
{
    [TestMethod]
    [DataRow("smeg", "0A58CF64530D823F", 1, Pkcs12KeyDerivation.EncryptionKey, "8AAAE6297B6CB04642AB5B077851284EB7128F1A2A7FBCA3")]
    [DataRow("smeg", "0A58CF64530D823F", 1, Pkcs12KeyDerivation.InitializationVector, "79993DFE048D3B76")]
    [DataRow("queeg", "05DEC959ACFF72F7", 1000, Pkcs12KeyDerivation.EncryptionKey, "ED2034E36328830FF09DF1E1A07DD357185DAC0D4F9EB3D4")]
    [DataRow("queeg", "05DEC959ACFF72F7", 1000, Pkcs12KeyDerivation.InitializationVector, "11DEDAD7758D4860")]
    public void DeriveWithSha1_PublishedVector_GivesItsBytes(string password, string salt, int iterations, int diversifier, string expected)
    {
        byte[] derived = new byte[expected.Length / 2];

        Pkcs12KeyDerivation.DeriveWithSha1(password, Convert.FromHexString(salt), iterations, (byte)diversifier, derived);

        Assert.AreEqual(expected, Convert.ToHexString(derived));
    }

    // The bytes are one stream: a shorter request gives the start of a longer one.
    [TestMethod]
    public void DeriveWithSha1_AShorterDestination_GivesTheStartOfTheStream()
    {
        byte[] sixty = new byte[60];
        byte[] twenty = new byte[20];

        Pkcs12KeyDerivation.DeriveWithSha1("smeg", [1, 2, 3], 3, Pkcs12KeyDerivation.EncryptionKey, sixty);
        Pkcs12KeyDerivation.DeriveWithSha1("smeg", [1, 2, 3], 3, Pkcs12KeyDerivation.EncryptionKey, twenty);

        CollectionAssert.AreEqual(sixty[..20], twenty);
        CollectionAssert.AreNotEqual(sixty[20..40], twenty);
    }

    // Appendix B.2 steps 2 to 5 for one iteration, no salt and an empty password: SHA-1 of a block of the diversifier and one of zeros.
    [TestMethod]
    public void DeriveWithSha1_WithNoSaltAndAnEmptyPassword_HashesTheDiversifierAndTheTerminatingNull()
    {
        byte[] derived = new byte[20];

        Pkcs12KeyDerivation.DeriveWithSha1(string.Empty, [], 1, Pkcs12KeyDerivation.EncryptionKey, derived);

        CollectionAssert.AreEqual(SHA1.HashData([.. Enumerable.Repeat((byte)1, 64), .. new byte[64]]), derived);
    }

    // The same without the password's block, since there is not even a terminating null.
    [TestMethod]
    public void DeriveWithSha1_WithNoSaltAndNoPassword_HashesTheDiversifierAlone()
    {
        byte[] derived = new byte[20];

        Pkcs12KeyDerivation.DeriveWithSha1(null, [], 1, Pkcs12KeyDerivation.EncryptionKey, derived);

        CollectionAssert.AreEqual(SHA1.HashData([.. Enumerable.Repeat((byte)1, 64)]), derived);
    }

    [TestMethod]
    public void DeriveWithSha1_WithNoIteration_IsRefused() =>
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => Pkcs12KeyDerivation.DeriveWithSha1("smeg", [1], 0, Pkcs12KeyDerivation.EncryptionKey, new byte[8]));
}
