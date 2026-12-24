using System.Text;

namespace Curl.Console;

/// <summary>
/// Reads the file name a <c>Location</c> header line points at: the text after the last
/// <c>/</c> or <c>\</c> of the value once its query and fragment are dropped, still percent-encoded, which
/// curl 8.23.0 names a <c>-J</c> file after when no <c>Content-Disposition</c> names it, with
/// or without <c>-L</c> (upstream tests 1642 and 1643, BL-1809; STD-307, BL-6439).
/// </summary>
internal static class RedirectLocationFileName
{
    /// <summary>The header's name and colon, matched without regard to case.</summary>
    private const string LocationPrefix = "Location:";

    /// <summary>The blanks and line ending trimmed from a line and from its value.</summary>
    private static ReadOnlySpan<byte> Blanks => " \t\r\n"u8;

    /// <summary>
    /// Finds the file name in one header line.
    /// </summary>
    /// <param name="line">One header line, its line ending included or not.</param>
    /// <param name="fileNameEncoding">The encoding the name's bytes are read in, as a <c>Content-Disposition</c> name's are.</param>
    /// <returns>
    /// The text after the last <c>/</c> or <c>\</c> of the <c>Location</c> value, its query and fragment dropped
    /// (for an absolute URL with no path, its host and port); empty when the value ends in one of
    /// them, in <c>.</c> or <c>..</c>, or holds only a query, when curl 8.24.0 keeps the name the file had; or
    /// <see langword="null" /> when the line is not a <c>Location</c> line.
    /// </returns>
    /// <remarks>
    /// Measured with System32 curl 8.23.0 on 2026-12-05: <c>Location: http://h.example</c> names <c>h.example</c>. The
    /// backslash and the kept name: curl 8.24.0 on Windows and on Linux, 2026-12-23 (BL-7153).
    /// The name's bytes are read as UTF-8 on every platform, as System32 curl 8.23.0 names <c>Location: /été.txt</c>
    /// sent as UTF-8 <c>été.txt</c> (measured 2026-12-23, BL-7173, ADR-1850).
    /// </remarks>
    internal static string? Find(ReadOnlySpan<byte> line, Encoding fileNameEncoding)
    {
        ReadOnlySpan<byte> text = line.Trim(Blanks);
        if (text.Length < LocationPrefix.Length || !Ascii.EqualsIgnoreCase(text[..LocationPrefix.Length], LocationPrefix))
        {
            return null;
        }

        ReadOnlySpan<byte> url = text[LocationPrefix.Length..].Trim(Blanks);
        int end = url.IndexOfAny((byte)'?', (byte)'#');
        ReadOnlySpan<byte> beforeQuery = end < 0 ? url : url[..end];

        ReadOnlySpan<byte> lastSegment = beforeQuery[(beforeQuery.LastIndexOfAny((byte)'/', (byte)'\\') + 1)..];

        // curl resolves these dot segments, so the path ends in a slash; percent-encoded ones stay as they are.
        return lastSegment.SequenceEqual("."u8) || lastSegment.SequenceEqual(".."u8)
            ? string.Empty
            : fileNameEncoding.GetString(lastSegment);
    }
}
