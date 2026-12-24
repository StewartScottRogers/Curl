namespace Curl.Cryptography;

/// <summary>Checks <see cref="Sm4" /> with the examples of GB/T 32907-2016 appendix A, printed in draft-ribose-cfrg-sm4 appendix A.</summary>
[TestClass]
public sealed class Sm4Tests
{
    private const string Example = "0123456789ABCDEFFEDCBA9876543210";

    [TestMethod]
    public void EncryptBlock_Example1_GivesTheStandardsCiphertextAndDecryptBlockUndoesIt()
    {
        byte[] block = Convert.FromHexString(Example);
        using Sm4 cipher = new(block);

        cipher.EncryptBlock(block, block);
        Assert.AreEqual("681EDF34D206965E86B3E94F536E4246", Convert.ToHexString(block));

        cipher.DecryptBlock(block, block);
        Assert.AreEqual(Example, Convert.ToHexString(block));
    }

    [TestMethod]
    [TestCategory("LongRunning")]
    [RunsOnlyWhenLongRunningTestsAreEnabled]
    public void EncryptBlock_Example2AMillionTimes_GivesTheStandardsCiphertext()
    {
        byte[] block = Convert.FromHexString(Example);
        using Sm4 cipher = new(block);

        for (int time = 0; time < 1_000_000; time++)
        {
            cipher.EncryptBlock(block, block);
        }

        Assert.AreEqual("595298C7C6FD271F0402F804C33D3F66", Convert.ToHexString(block));
    }
    [TestMethod]
    public void TheKeySchedule_GivesTheStandardsRoundKeys()
    {
        using Sm4 cipher = new(Convert.FromHexString(Example));

        Assert.AreEqual(0xF12186F9U, cipher.EncryptionRoundKeys[0]);
        Assert.AreEqual(0x41662B61U, cipher.EncryptionRoundKeys[1]);
        Assert.AreEqual(0x9124A012U, cipher.EncryptionRoundKeys[31]);
        Assert.AreEqual(0x9124A012U, cipher.DecryptionRoundKeys[0]);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(15)]
    [DataRow(17)]
    [DataRow(32)]
    public void AKeyOrBlockOfAnotherLengthIsRefused(int length)
    {
        using Sm4 cipher = new(new byte[Sm4.KeySize]);

        Assert.ThrowsExactly<ArgumentException>(() => new Sm4(new byte[length]));
        Assert.ThrowsExactly<ArgumentException>(() => cipher.EncryptBlock(new byte[length], new byte[Sm4.BlockSize]));
        Assert.ThrowsExactly<ArgumentException>(() => cipher.DecryptBlock(new byte[Sm4.BlockSize], new byte[length]));
    }

    [TestMethod]
    public void Dispose_ZeroesTheRoundKeysAndEndsUse()
    {
        Sm4 cipher = new(Convert.FromHexString(Example));

        cipher.Dispose();

        Assert.IsFalse(cipher.EncryptionRoundKeys.ContainsAnyExcept(0U));
        Assert.IsFalse(cipher.DecryptionRoundKeys.ContainsAnyExcept(0U));
        Assert.ThrowsExactly<ObjectDisposedException>(() => cipher.EncryptBlock(new byte[Sm4.BlockSize], new byte[Sm4.BlockSize]));
    }
}
