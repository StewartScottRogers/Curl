using System.Text;

namespace Curl.Cryptography;

/// <summary>
/// Pins <see cref="Sha512T224" /> and <see cref="Sha512T256" /> to FIPS 180-4's examples (NIST's "SHA512_224.pdf" and
/// "SHA512_256.pdf": one block and two blocks) and to NIST's CAVP vectors for no bytes and for whole short messages.
/// </summary>
[TestClass]
public sealed class Sha512TruncatedTests
{
    private const string TwoBlocks = "abcdefghbcdefghicdefghijdefghijkefghijklfghijklmghijklmnhijklmnoijklmnopjklmnopqklmnopqrlmnopqrsmnopqrstnopqrstu";

    [TestMethod]
    [DataRow("abc", "4634270f707b6a54daae7530460842e20e37ed265ceee9a43e8924aa")]
    [DataRow(TwoBlocks, "23fec5bb94d60b23308192640b0c453335d664734fe40e7268674af9")]
    public void Sha512T224_OfAFipsExample_GivesThePublishedDigest(string message, string expected) =>
        Assert.AreEqual(expected, Digest<Sha512T224>(Encoding.ASCII.GetBytes(message)));

    [TestMethod]
    [DataRow("abc", "53048e2681941ef99b2e29b76b4c7dabe4c2d0c634fc6d46e0e2f13107e7af23")]
    [DataRow(TwoBlocks, "3928e184fb8690f840da3988121d31be65cb9d3ef83ee6146feac861e19b563a")]
    public void Sha512T256_OfAFipsExample_GivesThePublishedDigest(string message, string expected) =>
        Assert.AreEqual(expected, Digest<Sha512T256>(Encoding.ASCII.GetBytes(message)));

    [TestMethod]
    [DataRow("", "6ed0dd02806fa89e25de060c19d3ac86cabb87d6a0ddd05c333b84f4")]
    [DataRow("cf", "4199239e87d47b6feda016802bf367fb6e8b5655eff6225cb2668f4a")]
    [DataRow("6963446913771410", "21f6c373637e6a5e89d6e88811110c5c3fa12e497144912914c546e1")]
    public void Sha512T224_OfACavpMessage_GivesThePublishedDigest(string message, string expected) =>
        Assert.AreEqual(expected, Digest<Sha512T224>(Convert.FromHexString(message)));

    [TestMethod]
    [DataRow("", "c672b8d1ef56ed28ab87c3622c5114069bdd3ad7b8f9737498d0c01ecef0967a")]
    [DataRow("fa", "c4ef36923c64e51e875720e550298a5ab8a3f2f875b1e1a4c9b95babf7344fef")]
    [DataRow("b4e2e8501f54be91", "d25265bf9cbc0dd2f108a2f5e8f69db7d15e5b8fe9100fe887dae20b6e054fe8")]
    public void Sha512T256_OfACavpMessage_GivesThePublishedDigest(string message, string expected) =>
        Assert.AreEqual(expected, Digest<Sha512T256>(Convert.FromHexString(message)));

    private static string Digest<TCompression>(byte[] message)
        where TCompression : struct, IBigEndianCompressionFunction
    {
        var digest = new byte[TCompression.HashSize];
        FixedBlockMerkleDamgard<TCompression>.Hash([], [], message, message.Length, message.Length, digest);
        return Convert.ToHexStringLower(digest);
    }
}
