namespace Curl.Cryptography;

/// <summary>
/// Checks <see cref="Idea" /> with the example of X. Lai's "On the Design and Security of Block Ciphers" and the test vector its patent
/// holder, Ascom, published; OpenSSL 3.5.9 gives the same for both.
/// </summary>
[TestClass]
public sealed class IdeaTests
{
    private const string LaisKey = "00010002000300040005000600070008";

    [TestMethod]
    [DataRow(LaisKey, "0000000100020003", "11FBED2B01986DE5", DisplayName = "Lai")]
    [DataRow("2BD6459F82C5B300952C49104881FF48", "F129A6601EF62A47", "EA024714AD5C4D84", DisplayName = "Ascom")]
    public void EncryptBlock_GivesThePublishedCiphertextAndDecryptBlockUndoesIt(string key, string plaintext, string ciphertext)
    {
        byte[] block = Convert.FromHexString(plaintext);
        using Idea cipher = new(Convert.FromHexString(key));

        cipher.EncryptBlock(block, block);
        Assert.AreEqual(ciphertext, Convert.ToHexString(block));

        cipher.DecryptBlock(block, block);
        Assert.AreEqual(plaintext, Convert.ToHexString(block));
    }

    // 0 stands for 65536 in the multiplication, so a key and a block of zeros reach its edge.
    [TestMethod]
    [DataRow("00000000000000000000000000000000", "0000000000000000")]
    [DataRow("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF", "FFFFFFFFFFFFFFFF")]
    public void DecryptBlock_UndoesEncryptBlockAtTheEdges(string key, string plaintext)
    {
        byte[] block = Convert.FromHexString(plaintext);
        using Idea cipher = new(Convert.FromHexString(key));

        cipher.EncryptBlock(block, block);
        cipher.DecryptBlock(block, block);

        Assert.AreEqual(plaintext, Convert.ToHexString(block));
    }

    [TestMethod]
    public void Multiply_IsTheProductModulo65537_AndInvertItsInverse()
    {
        ushort[] values = [0, 1, 2, 3, 0x7FFF, 0x8000, 0x8001, 0xFFFE, 0xFFFF];

        foreach (ushort left in values)
        {
            foreach (ushort right in values)
            {
                ulong product = (left == 0 ? 65536UL : left) * (right == 0 ? 65536UL : right) % 65537;
                Assert.AreEqual((ushort)product, Idea.Multiply(left, right), $"{left} * {right}");
            }

            Assert.AreEqual((ushort)1, Idea.Multiply(left, Idea.Invert(left)), $"the inverse of {left}");
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(7)]
    [DataRow(9)]
    [DataRow(24)]
    public void AKeyOrBlockOfAnotherLengthIsRefused(int length)
    {
        using Idea cipher = new(new byte[Idea.KeySize]);

        Assert.ThrowsExactly<ArgumentException>(() => new Idea(new byte[length]));
        Assert.ThrowsExactly<ArgumentException>(() => cipher.EncryptBlock(new byte[length], new byte[Idea.BlockSize]));
        Assert.ThrowsExactly<ArgumentException>(() => cipher.DecryptBlock(new byte[Idea.BlockSize], new byte[length]));
    }

    [TestMethod]
    public void Dispose_ZeroesTheSubkeysAndEndsUse()
    {
        Idea cipher = new(Convert.FromHexString(LaisKey));

        cipher.Dispose();

        Assert.IsFalse(cipher.EncryptionSubkeys.ContainsAnyExcept((ushort)0));
        Assert.IsFalse(cipher.DecryptionSubkeys.ContainsAnyExcept((ushort)0));
        Assert.ThrowsExactly<ObjectDisposedException>(() => cipher.EncryptBlock(new byte[Idea.BlockSize], new byte[Idea.BlockSize]));
    }
}
