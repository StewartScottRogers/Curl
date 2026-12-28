using System.Text;

namespace Curl.Console;

/// <summary>
/// Gives this Windows machine's ANSI code page, which curl's official Windows build, not a Unicode build,
/// reads a <c>-J</c> file name's bytes in (measured with curl 8.24.0, BL-7498).
/// </summary>
internal static class WindowsAnsiCodePage
{
    /// <summary>Gets the machine's ANSI code page, such as Windows-1252; UTF-8 where that is the code page.</summary>
    /// <remarks>Code page 0 asks Windows for the active one; the provider has no table for UTF-8 and gives none then.</remarks>
    internal static Encoding Active => OrUtf8(CodePagesEncodingProvider.Instance.GetEncoding(0));

    /// <summary>Gives <paramref name="codePage" />, or UTF-8 when there is none.</summary>
    /// <param name="codePage">The code page the provider found.</param>
    /// <returns>An encoding that reads no byte as a lone surrogate.</returns>
    internal static Encoding OrUtf8(Encoding? codePage) => codePage ?? Encoding.UTF8;
}
