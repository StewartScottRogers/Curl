using System.Text;

namespace Curl.Extension.Abstractions;

/// <summary>
/// Escapes the control characters in text a server sent, before an extension puts it in its own message or list line, so
/// the text can neither drive the terminal nor add lines (BL-7167). A download's bytes are not escaped.
/// </summary>
public static class ServerTextEscaping
{
    /// <summary>Writes each control character (C0, DEL and C1) as <c>\xHH</c> and keeps every other character.</summary>
    /// <param name="text">The server's text.</param>
    /// <returns>The text with no control character.</returns>
    public static string EscapeControlCharacters(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return string.Concat(text.Select(character => char.IsControl(character) ? $"\\x{(int)character:X2}" : character.ToString()));
    }

    /// <summary>
    /// Writes a name a server listed so that it takes one line and can be read back: each control character as
    /// <c>\xHH</c> (its code point), and a backslash already followed by <c>x</c> and two hexadecimal digits as
    /// <c>\x5C</c>. Every other character stays, so replacing each <c>\xHH</c>, left to right, with the character of that
    /// code point gives the name back (ADR-1887).
    /// </summary>
    /// <param name="name">The server's name.</param>
    /// <returns>The name with no control character.</returns>
    public static string EscapeListedName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var escaped = new StringBuilder(name.Length);
        for (var index = 0; index < name.Length; index++)
        {
            if (ReadsAsAnEscape(name, index))
            {
                escaped.Append(@"\x5C");
            }
            else
            {
                escaped.Append(name[index]);
            }
        }

        return EscapeControlCharacters(escaped.ToString());
    }

    private static bool ReadsAsAnEscape(string name, int index) =>
        index + 3 < name.Length
        && name[index] == '\\'
        && name[index + 1] == 'x'
        && char.IsAsciiHexDigit(name[index + 2])
        && char.IsAsciiHexDigit(name[index + 3]);
}
