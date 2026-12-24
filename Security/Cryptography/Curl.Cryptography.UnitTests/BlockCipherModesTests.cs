using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>Checks <see cref="BlockCipherModes" /> with the AES-128 vectors of NIST SP 800-38A appendix F.</summary>
[TestClass]
public sealed class BlockCipherModesTests
{
    private const int BlockSize = 16;

    private static readonly byte[] Key = Convert.FromHexString("2B7E151628AED2A6ABF7158809CF4F3C");

    private static readonly byte[] InitializationVector = Convert.FromHexString("000102030405060708090A0B0C0D0E0F");

    private static readonly byte[] InitialCounter = Convert.FromHexString("F0F1F2F3F4F5F6F7F8F9FAFBFCFDFEFF");

    private static readonly byte[] Plaintext = Convert.FromHexString(
        "6BC1BEE22E409F96E93D7E117393172AAE2D8A571E03AC9C9EB76FAC45AF8E51" +
        "30C81C46A35CE411E5FBC1191A0A52EFF69F2445DF4F9B17AD2B417BE66C3710");

    // Appendix F.1.2.
    private static readonly byte[] EcbCiphertext = Convert.FromHexString(
        "3AD77BB40D7A3660A89ECAF32466EF97F5D3D58503B9699DE785895A96FDBAAF" +
        "43B1CD7F598ECE23881B00E3ED0306887B0C785E27E8AD3F8223207104725DD4");

    // Appendix F.2.2.
    private static readonly byte[] CbcCiphertext = Convert.FromHexString(
        "7649ABAC8119B246CEE98E9B12E9197D5086CB9B507219EE95DB113A917678B2" +
        "73BED6B8E3C1743B7116E69E222295163FF1CAA1681FAC09120ECA307586E1A7");

    // Appendix F.3.14.
    private static readonly byte[] CfbCiphertext = Convert.FromHexString(
        "3B3FD92EB72DAD20333449F8E83CFB4AC8A64537A0B3A93FCDE3CDAD9F1CE58B" +
        "26751F67A3CBB140B1808CF187A4F4DFC04B05357C5D1C0EEAC4C66F9FF7F2E6");

    // Appendix F.4.2.
    private static readonly byte[] OfbCiphertext = Convert.FromHexString(
        "3B3FD92EB72DAD20333449F8E83CFB4A7789508D16918F03F53C52DAC54ED825" +
        "9740051E9C5FECF64344F7A82260EDCC304C6528F659C77866A510D9C1D6AE5E");

    // Appendix F.5.2.
    private static readonly byte[] CtrCiphertext = Convert.FromHexString(
        "874D6191B620E3261BEF6864990DB6CE9806F66B7970FDFF8617187BB9FFFDFF" +
        "5AE4DF3EDBD5D35E5B4F09020DB03EAB1E031DDA2FBE03D1792170A0F3009CEE");

    [TestMethod]
    public void DecryptEcb_DecryptsTheVector() =>
        CollectionAssert.AreEqual(Plaintext, BlockCipherModes.DecryptEcb(DecryptBlock, BlockSize, EcbCiphertext));

    [TestMethod]
    public void DecryptCbc_DecryptsTheVector() =>
        CollectionAssert.AreEqual(Plaintext, BlockCipherModes.DecryptCbc(DecryptBlock, InitializationVector, CbcCiphertext));

    // The vector cut short stands for a message that is not whole blocks: these modes give a prefix for a prefix.
    [TestMethod]
    [DataRow(64)]
    [DataRow(63)]
    [DataRow(17)]
    [DataRow(1)]
    [DataRow(0)]
    public void TheStreamModes_DecryptTheVectorsAtAnyLength(int length)
    {
        CollectionAssert.AreEqual(Plaintext[..length], BlockCipherModes.DecryptCfb(EncryptBlock, InitializationVector, CfbCiphertext.AsSpan(0, length)), "CFB");
        CollectionAssert.AreEqual(Plaintext[..length], BlockCipherModes.ApplyOfb(EncryptBlock, InitializationVector, OfbCiphertext.AsSpan(0, length)), "OFB");
        CollectionAssert.AreEqual(Plaintext[..length], BlockCipherModes.ApplyCtr(EncryptBlock, InitialCounter, CtrCiphertext.AsSpan(0, length)), "CTR");
    }

    [TestMethod]
    public void ApplyCtr_WrapsTheCounterToZero()
    {
        byte[] ones = [.. Enumerable.Repeat((byte)0xFF, BlockSize)];

        byte[] keyStream = BlockCipherModes.ApplyCtr(EncryptBlock, ones, new byte[2 * BlockSize]);

        byte[] expected = new byte[2 * BlockSize];
        EncryptBlock(ones, expected.AsSpan(0, BlockSize));
        EncryptBlock(new byte[BlockSize], expected.AsSpan(BlockSize));
        CollectionAssert.AreEqual(expected, keyStream);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(15)]
    [DataRow(17)]
    public void TheBlockModes_RefuseAPartialBlock(int length)
    {
        Assert.ThrowsExactly<CryptographicException>(() => BlockCipherModes.DecryptEcb(DecryptBlock, BlockSize, new byte[length]));
        Assert.ThrowsExactly<CryptographicException>(() => BlockCipherModes.DecryptCbc(DecryptBlock, InitializationVector, new byte[length]));
    }

    private static void EncryptBlock(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        using Aes aes = Aes.Create();
        aes.SetKey(Key);
        aes.EncryptEcb(source, destination, PaddingMode.None);
    }

    private static void DecryptBlock(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        using Aes aes = Aes.Create();
        aes.SetKey(Key);
        aes.DecryptEcb(source, destination, PaddingMode.None);
    }
}
