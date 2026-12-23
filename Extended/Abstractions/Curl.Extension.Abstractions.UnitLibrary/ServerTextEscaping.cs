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
}
