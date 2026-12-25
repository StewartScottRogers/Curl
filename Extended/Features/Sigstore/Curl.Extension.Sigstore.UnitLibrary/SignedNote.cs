using System.Text;

namespace Curl.Extension.Sigstore;

/// <summary>
/// A signed note (C2SP <c>signed-note</c>): a text, an empty line, and one or more signature lines. The text must not be
/// used before <see cref="IsSignedBy" /> has verified it.
/// </summary>
internal sealed class SignedNote
{
    private const string SignatureLineStart = "\u2014 ";
    private const string EmptyLine = "\n\n";
    private const int KeyIdLength = 4;

    private readonly IReadOnlyList<SignatureLine> signatures;

    private SignedNote(string text, IReadOnlyList<SignatureLine> signatures)
    {
        Text = text;
        this.signatures = signatures;
    }

    /// <summary>Gets the signed text, its last newline included.</summary>
    public string Text { get; }

    /// <summary>Reads a signed note.</summary>
    /// <param name="note">The note.</param>
    /// <returns>The note, or <see langword="null" /> when it is not in the format, one malformed signature line included.</returns>
    public static SignedNote? Parse(string note)
    {
        var textEnd = note.LastIndexOf(EmptyLine, StringComparison.Ordinal);
        if (textEnd < 0 || !note.EndsWith('\n') || HoldsControlCharacter(note))
        {
            return null;
        }

        return SignaturesIn(note[(textEnd + EmptyLine.Length)..]) is { Count: > 0 } signatures ? new(note[..(textEnd + 1)], signatures) : null;
    }

    /// <summary>
    /// Tells whether <paramref name="log" /> signed the text. Lines by other keys, such as those of witnesses, are ignored,
    /// as the specification asks; a second line by the log's key is refused, as C2SP <c>tlog-checkpoint</c> forbids it.
    /// </summary>
    /// <param name="log">The log.</param>
    /// <returns><see langword="true" /> when exactly one line has the log's key name and key ID, and its signature verifies.</returns>
    public bool IsSignedBy(TransparencyLogKey log)
    {
        var keyId = log.CheckpointKeyId;
        SignatureLine[] byLog = [.. signatures.Where(line => line.KeyName == log.Name && line.KeyId.AsSpan().SequenceEqual(keyId))];
        return byLog.Length == 1 && log.Verifies(Encoding.UTF8.GetBytes(Text), byLog[0].Signature);
    }

    private static bool HoldsControlCharacter(string note) => note.Any(character => character < ' ' && character != '\n');

    private static List<SignatureLine>? SignaturesIn(string text)
    {
        var lines = text.Split('\n')[..^1];
        List<SignatureLine> signatures = [.. lines.Select(SignatureLineIn).OfType<SignatureLine>()];
        return signatures.Count == lines.Length ? signatures : null;
    }

    private static SignatureLine? SignatureLineIn(string line)
    {
        if (!line.StartsWith(SignatureLineStart, StringComparison.Ordinal))
        {
            return null;
        }

        var fields = line[SignatureLineStart.Length..].Split(' ');
        return fields.Length == 2 && IsKeyName(fields[0]) && CanonicalBase64.Decode(fields[1]) is { Length: > KeyIdLength } signature
            ? new(fields[0], signature[..KeyIdLength], signature[KeyIdLength..])
            : null;
    }

    private static bool IsKeyName(string name) => name.Length > 0 && !name.Any(character => char.IsWhiteSpace(character) || character == '+');

    private sealed record SignatureLine(string KeyName, byte[] KeyId, byte[] Signature);
}
