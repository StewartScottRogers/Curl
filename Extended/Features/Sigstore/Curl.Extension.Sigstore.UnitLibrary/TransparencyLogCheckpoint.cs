using System.Globalization;
using System.Security.Cryptography;

namespace Curl.Extension.Sigstore;

/// <summary>A transparency log's tree head: the text of the signed note C2SP <c>tlog-checkpoint</c> specifies.</summary>
/// <param name="Origin">The log's own name for itself.</param>
/// <param name="TreeSize">How many entries the tree holds.</param>
/// <param name="RootHash">The tree's root hash.</param>
internal sealed record TransparencyLogCheckpoint(string Origin, long TreeSize, byte[] RootHash)
{
    private const int MandatoryLines = 3;

    /// <summary>Reads a checkpoint.</summary>
    /// <param name="noteText">The signed note's text, its last newline included.</param>
    /// <returns>The checkpoint, or <see langword="null" /> when the text is not one. Extension lines are not kept.</returns>
    public static TransparencyLogCheckpoint? Parse(string noteText)
    {
        var lines = noteText.Split('\n')[..^1];
        if (lines.Length < MandatoryLines || lines.Contains(string.Empty))
        {
            return null;
        }

        return TreeSizeIn(lines[1]) is { } treeSize && RootHashIn(lines[2]) is { } rootHash ? new(lines[0], treeSize, rootHash) : null;
    }

    /// <summary>
    /// Tells whether <paramref name="log" /> is the log the checkpoint names. A Rekor v1 log adds <c> - </c> and its tree ID
    /// to its name, as in <c>rekor.sigstore.dev - 2605736670972794746</c>.
    /// </summary>
    /// <param name="log">The log.</param>
    /// <returns><see langword="true" /> when it is.</returns>
    public bool IsOf(TransparencyLogKey log) =>
        Origin == log.Name || Origin.StartsWith(log.Name + " - ", StringComparison.Ordinal);

    private static byte[]? RootHashIn(string line) =>
        CanonicalBase64.Decode(line) is { Length: SHA256.HashSizeInBytes } rootHash ? rootHash : null;

    // The specification allows no sign and no extra leading zero.
    private static long? TreeSizeIn(string line) =>
        long.TryParse(line, NumberStyles.None, CultureInfo.InvariantCulture, out var size) && size.ToString(CultureInfo.InvariantCulture) == line ? size : null;
}
