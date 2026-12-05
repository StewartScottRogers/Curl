using Curl.Protocol.Abstractions;

namespace Curl.Cli;

/// <summary>
/// Reads the bytes of a header file (<c>-H @file</c>, <c>--proxy-header @file</c>,
/// <c>-F ...;headers=@file</c>) as text the request side encodes back into those same bytes, since
/// curl 8.22.0 sends a header file's bytes unchanged and never transcodes them (CGR-020, BL-3549).
/// </summary>
public static class HeaderFileText
{
    /// <summary>
    /// Gives <paramref name="contents"/> as text: read as UTF-8 with each byte UTF-8 cannot read as the lone
    /// surrogate U+DC00 plus the byte, which the request side writes back as that byte, on every platform
    /// (Windows' curl is a Unicode build, ADR-1542).
    /// </summary>
    /// <param name="contents">The file's bytes.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="contents"/> is <see langword="null"/>.</exception>
    public static string Read(byte[] contents)
    {
        ArgumentNullException.ThrowIfNull(contents);

        return SurrogateEscapeUtf8.Decode(contents);
    }
}
