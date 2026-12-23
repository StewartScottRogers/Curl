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

    /// <summary>
    /// Finds the file name in one header line.
    /// </summary>
    /// <param name="line">One header line, its line ending included or not.</param>
    /// <returns>
    /// The text after the last <c>/</c> or <c>\</c> of the <c>Location</c> value, its query and fragment dropped
    /// (for an absolute URL with no path, its host and port); empty when the value ends in one of
    /// them, in <c>.</c> or <c>..</c>, or holds only a query, when curl 8.24.0 keeps the name the file had; or
    /// <see langword="null" /> when the line is not a <c>Location</c> line.
    /// </returns>
    /// <remarks>
    /// Measured with System32 curl 8.23.0 on 2026-12-05: <c>Location: http://h.example</c> names <c>h.example</c>. The
    /// backslash and the kept name: curl 8.24.0 on Windows and on Linux, 2026-12-23 (BL-7153).
    /// </remarks>
    internal static string? Find(ReadOnlySpan<byte> line)
    {
        string text = System.Text.Encoding.Latin1.GetString(line).Trim();
        if (!text.StartsWith(LocationPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string url = text[LocationPrefix.Length..].Trim();
        int end = url.IndexOfAny(['?', '#']);
        string beforeQuery = end < 0 ? url : url[..end];

        string lastSegment = beforeQuery[(beforeQuery.LastIndexOfAny(['/', '\\']) + 1)..];

        // curl resolves these dot segments, so the path ends in a slash; percent-encoded ones stay as they are.
        return lastSegment is "." or ".." ? string.Empty : lastSegment;
    }
}
