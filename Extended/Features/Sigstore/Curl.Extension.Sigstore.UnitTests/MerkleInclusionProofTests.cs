using System.Security.Cryptography;

namespace Curl.Extension.Sigstore.UnitTests;

[TestClass]
public sealed class MerkleInclusionProofTests
{
    // The leaves and roots of the certificate-transparency project's RFC 6962 Merkle tree tests.
    private static readonly byte[][] Leaves =
    [
        [], [0x00], [0x10], [0x20, 0x21], [0x30, 0x31], [0x40, 0x41, 0x42, 0x43],
        [0x50, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56, 0x57],
        [0x60, 0x61, 0x62, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69, 0x6a, 0x6b, 0x6c, 0x6d, 0x6e, 0x6f],
        [1], [2], [3], [4], [5], [6], [7], [8], [9],
    ];

    [TestMethod]
    [DataRow(1, "6e340b9cffb37a989ca544e6bb780a2c78901d3fb33738768511a30617afa01d")]
    [DataRow(8, "5dc9da79a70659a9ad559cb701ded9a2ab9d823aad2f4960cfe370eff4604328")]
    public void LeadsToRootFrom_EveryLeafOfAKnownTree_IsTrue_Rfc6962(int size, string root)
    {
        for (var index = 0; index < size; index++)
        {
            Assert.IsTrue((ProofOf(index, size) with { RootHash = Convert.FromHexString(root) }).LeadsToRootFrom(Leaves[index]));
        }
    }

    [TestMethod]
    public void LeadsToRootFrom_EveryLeafOfEveryTreeUpTo17_IsTrueOnlyForItsIndexLeafPathAndRoot_Rfc9162Section2_1_3_2()
    {
        for (var size = 1; size <= Leaves.Length; size++)
        {
            for (var index = 0; index < size; index++)
            {
                var proof = ProofOf(index, size);
                Assert.IsTrue(proof.LeadsToRootFrom(Leaves[index]), $"leaf {index} of {size}");
                Assert.IsFalse(proof.LeadsToRootFrom([.. Leaves[index], 1]), "another leaf");
                Assert.IsFalse((proof with { RootHash = SHA256.HashData(proof.RootHash) }).LeadsToRootFrom(Leaves[index]), "another root");
                Assert.IsFalse((proof with { RootHash = [] }).LeadsToRootFrom(Leaves[index]), "no root");
                Assert.IsFalse((proof with { Hashes = [.. proof.Hashes, new byte[32]] }).LeadsToRootFrom(Leaves[index]), "a longer path");
                for (var other = -1; other <= size; other++)
                {
                    Assert.AreEqual(other == index, (proof with { LogIndex = other }).LeadsToRootFrom(Leaves[index]), $"leaf {index} of {size} as {other}");
                }

                for (var hash = 0; hash < proof.Hashes.Count; hash++)
                {
                    Assert.IsFalse((proof with { Hashes = Without(proof.Hashes, hash) }).LeadsToRootFrom(Leaves[index]), "a shorter path");
                    Assert.IsFalse((proof with { Hashes = Replacing(proof.Hashes, hash, SHA256.HashData(proof.Hashes[hash])) }).LeadsToRootFrom(Leaves[index]), "a changed hash");
                }
            }
        }
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(-8L)]
    [DataRow(4L)]
    [DataRow(9L)]
    [DataRow(16L)]
    [DataRow(long.MaxValue)]
    public void LeadsToRootFrom_AnotherTreeSizeOfAnotherHeight_IsFalse(long treeSize)
    {
        Assert.IsFalse((ProofOf(3, 8) with { TreeSize = treeSize }).LeadsToRootFrom(Leaves[3]));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(31)]
    [DataRow(33)]
    public void LeadsToRootFrom_AHashThatIsNot32Bytes_IsFalseEvenWhenItWouldLeadToTheRoot(int length)
    {
        var sibling = new byte[length];
        var root = SHA256.HashData([1, .. sibling, .. SHA256.HashData([0, 7])]);

        Assert.IsFalse(new MerkleInclusionProof(1, 2, root, [sibling], string.Empty).LeadsToRootFrom([7]));
    }

    private static MerkleInclusionProof ProofOf(int index, int size) => new(index, size, RootOf(Leaves[..size]), PathTo(index, Leaves[..size]), string.Empty);

    private static List<byte[]> Without(IReadOnlyList<byte[]> hashes, int index) => [.. hashes.Where((_, at) => at != index)];

    private static List<byte[]> Replacing(IReadOnlyList<byte[]> hashes, int index, byte[] hash) => [.. hashes.Select((each, at) => at == index ? hash : each)];

    // RFC 6962 section 2.1: the tree head, written as the recursion there.
    private static byte[] RootOf(byte[][] leaves) =>
        leaves.Length == 1
            ? SHA256.HashData([0, .. leaves[0]])
            : SHA256.HashData([1, .. RootOf(leaves[..Split(leaves.Length)]), .. RootOf(leaves[Split(leaves.Length)..])]);

    // RFC 6962 section 2.1.1: the audit path, written as the recursion there.
    private static List<byte[]> PathTo(int index, byte[][] leaves)
    {
        if (leaves.Length == 1)
        {
            return [];
        }

        var split = Split(leaves.Length);
        return index < split
            ? [.. PathTo(index, leaves[..split]), RootOf(leaves[split..])]
            : [.. PathTo(index - split, leaves[split..]), RootOf(leaves[..split])];
    }

    // The largest power of two below the number of leaves.
    private static int Split(int count)
    {
        var split = 1;
        while (split * 2 < count)
        {
            split *= 2;
        }

        return split;
    }
}
