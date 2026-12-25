using System.Security.Cryptography;

namespace Curl.Extension.Sigstore;

/// <summary>
/// The parts of a bundle's <c>inclusionProof</c> (protobuf-specs <c>InclusionProof</c>): the audit path from a log entry to
/// the root of the log's RFC 6962 Merkle tree with SHA-256. Nothing here is authenticated: a path that leads to
/// <paramref name="RootHash" /> proves something only once the log's signed checkpoint states that root.
/// </summary>
/// <param name="LogIndex">The entry's index in the tree. A Rekor v1 entry's own <c>logIndex</c> counts every shard of the log, so it differs.</param>
/// <param name="TreeSize">How many entries the tree holds.</param>
/// <param name="RootHash">The tree's root hash.</param>
/// <param name="Hashes">The audit path, from the leaf's sibling to the root's child.</param>
/// <param name="CheckpointEnvelope">The <c>checkpoint.envelope</c>, a signed note; empty when absent.</param>
internal sealed record MerkleInclusionProof(long LogIndex, long TreeSize, byte[] RootHash, IReadOnlyList<byte[]> Hashes, string CheckpointEnvelope)
{
    private const byte LeafPrefix = 0;
    private const byte NodePrefix = 1;

    /// <summary>Tells whether the audit path leads from an entry to <see cref="RootHash" />, as RFC 9162 section 2.1.3.2 verifies it.</summary>
    /// <param name="entry">The entry's bytes, as the log stored them.</param>
    /// <returns><see langword="true" /> when it does.</returns>
    public bool LeadsToRootFrom(byte[] entry) =>
        LogIndex >= 0 && LogIndex < TreeSize
        && Hashes.All(hash => hash.Length == SHA256.HashSizeInBytes)
        && RootAbove(SHA256.HashData([LeafPrefix, .. entry])) is { } root
        && root.AsSpan().SequenceEqual(RootHash);

    // Gives none when the path is longer or shorter than the tree is high at the index.
    private byte[]? RootAbove(byte[] leafHash)
    {
        var index = LogIndex;
        var lastIndex = TreeSize - 1;
        var root = leafHash;
        foreach (var sibling in Hashes)
        {
            if (lastIndex == 0)
            {
                return null;
            }

            if (IsRightChild(index) || index == lastIndex)
            {
                root = SHA256.HashData([NodePrefix, .. sibling, .. root]);
                (index, lastIndex) = SkipLevelsWithoutSibling(index, lastIndex);
            }
            else
            {
                root = SHA256.HashData([NodePrefix, .. root, .. sibling]);
            }

            index >>= 1;
            lastIndex >>= 1;
        }

        return lastIndex == 0 ? root : null;
    }

    private static bool IsRightChild(long index) => (index & 1) == 1;

    // The last node of a level that is a left child has no sibling: it stands for its parent too.
    private static (long Index, long LastIndex) SkipLevelsWithoutSibling(long index, long lastIndex)
    {
        while (!IsRightChild(index) && index != 0)
        {
            index >>= 1;
            lastIndex >>= 1;
        }

        return (index, lastIndex);
    }
}
