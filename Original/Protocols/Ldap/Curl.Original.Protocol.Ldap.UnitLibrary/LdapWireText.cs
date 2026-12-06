using System.Text;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Turns the text an LDAP URL names - its DN, attributes and filter, held as byte strings,
/// one <see cref="char" /> per byte - into the bytes each reference build puts on the wire
/// (ADR-0166, measured by BL-587; ADR-1547 changed the Windows build).
/// </summary>
/// <remarks>
/// Both builds send the URL's bytes as they are: curl 8.23.0's Windows build is a Unicode build,
/// so <c>%C3%A9</c> goes out as <c>c3 a9</c>. The ANSI build of curl 8.22 and earlier read the
/// bytes in Windows-1252 and sent UTF-8, which doubled the encoding; the targeted curl no longer
/// does (BL-6437). What WinLDAP's ANSI entry points hand back, a server's attribute
/// name, still goes through Windows-1252 (<see cref="ToWindowsAnsi" />).
/// </remarks>
internal static class LdapWireText
{
    /// <summary>Windows-1252's characters for the bytes 0x80 to 0x9F; every other byte is its Latin-1 character.</summary>
    private const string Windows1252High =
        "€\u0081‚ƒ„…†‡ˆ‰Š‹Œ\u008DŽ\u008F" +
        "\u0090‘’“”•–—˜™š›œ\u009DžŸ";

    /// <summary>Gets the bytes <paramref name="dialect" />'s build sends for <paramref name="byteString" />.</summary>
    /// <param name="dialect">The build to answer as.</param>
    /// <param name="byteString">The text, one <see cref="char" /> (0 to 255) per byte.</param>
    /// <returns>The bytes on the wire.</returns>
    public static byte[] Encode(LdapDialect dialect, string byteString) => Encoding.Latin1.GetBytes(byteString);

    /// <summary>Gets the byte string of <paramref name="text" />'s UTF-8 bytes.</summary>
    /// <param name="text">Text as a URL holds it.</param>
    /// <returns>One <see cref="char" /> per UTF-8 byte.</returns>
    public static string ToByteString(string text) => Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(text));

    /// <summary>
    /// Gets the Windows-1252 bytes WinLDAP's ANSI entry points hand curl for UTF-8 text the
    /// server sent, such as an attribute name (measured by BL-588; a DN is no longer converted, BL-6438).
    /// </summary>
    /// <param name="utf8">The text as the server sent it.</param>
    /// <returns>
    /// One byte per UTF-16 code unit: its Windows-1252 byte, or <c>?</c> when it has none, so a
    /// character outside the Basic Multilingual Plane is <c>??</c>; an invalid UTF-8 sequence
    /// is one <c>?</c> per maximal invalid subpart.
    /// </returns>
    public static byte[] ToWindowsAnsi(byte[] utf8) => [.. Encoding.UTF8.GetString(utf8).Select(ToWindows1252)];

    /// <summary>
    /// Gets a value indicating whether WinLDAP finds an attribute named <paramref name="utf8" />
    /// again by its ANSI name: whether every character of the name has a Windows-1252 byte.
    /// curl asks WinLDAP for an attribute's values by the ANSI name it was given, so an
    /// attribute whose name does not survive the trip back comes out with no values.
    /// </summary>
    /// <param name="utf8">The attribute name as the server sent it.</param>
    /// <returns><see langword="true" /> when the ANSI name reads back as the name.</returns>
    public static bool SurvivesWindowsAnsi(byte[] utf8)
    {
        string name = Encoding.UTF8.GetString(utf8);
        return string.Concat(ToWindowsAnsi(utf8).Select(octet => FromWindows1252((char)octet))) == name;
    }

    private static char FromWindows1252(char octet) =>
        octet is >= '\u0080' and <= '\u009F' ? Windows1252High[octet - 0x80] : octet;

    private static byte ToWindows1252(char character)
    {
        int high = Windows1252High.IndexOf(character, StringComparison.Ordinal);
        if (high >= 0)
        {
            return (byte)(0x80 + high);
        }

        return character is < '\u0080' or (>= ' ' and <= 'ÿ') ? (byte)character : (byte)'?';
    }
}
