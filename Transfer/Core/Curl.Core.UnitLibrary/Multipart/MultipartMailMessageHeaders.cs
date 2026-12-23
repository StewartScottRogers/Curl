using System.Text;

namespace Curl.Core.Multipart;

/// <summary>
/// Writes the header block that heads a MIME mail message, as curl 8.24.0 writes it from the
/// <c>-H</c> headers (measured, BL-6981): the first <c>Content-Type</c> header's value, even an empty one,
/// replaces <c>multipart/mixed</c> and takes the boundary, every <c>Content-Type</c> header is
/// left out of the headers that follow, and a <c>Mime-Version</c> header replaces curl's own.
/// </summary>
internal static class MultipartMailMessageHeaders
{
    private const string ContentTypeLabel = "Content-Type";

    private const string MimeVersionLabel = "Mime-Version";

    private const string DefaultContentType = "multipart/mixed";

    /// <summary>Gets the content type of the message <paramref name="messageHeaders" /> head, without its boundary.</summary>
    /// <param name="messageHeaders">The <c>-H</c> headers.</param>
    /// <returns>The first <c>Content-Type:</c> header's value, or <c>multipart/mixed</c> when there is none.</returns>
    internal static string ContentTypeOf(IReadOnlyList<string> messageHeaders) =>
        MultipartPartHeaders.FindHeaderValue(messageHeaders, ContentTypeLabel) ?? DefaultContentType;

    /// <summary>Formats the message's header block.</summary>
    /// <param name="labelledContentType">The content type and its boundary.</param>
    /// <param name="messageHeaders">The <c>-H</c> headers.</param>
    /// <returns>Every header line, each ending CRLF, followed by the CRLF that ends the block.</returns>
    internal static string Format(string labelledContentType, IReadOnlyList<string> messageHeaders)
    {
        StringBuilder block = new();
        block.Append($"{ContentTypeLabel}: {labelledContentType}\r\n");
        if (!messageHeaders.Any(NamesMimeVersion))
        {
            block.Append($"{MimeVersionLabel}: 1.0\r\n");
        }

        foreach (string header in messageHeaders.Where(header => !MultipartPartHeaders.IsHeader(header, ContentTypeLabel)))
        {
            block.Append(header).Append("\r\n");
        }

        return block.Append("\r\n").ToString();
    }

    /// <summary>
    /// Tells whether <paramref name="header" /> names <c>Mime-Version</c>, followed by <c>:</c> or
    /// <c>;</c>, as curl's <c>Curl_checkheaders</c> matches it.
    /// </summary>
    private static bool NamesMimeVersion(string header) =>
        header.Length > MimeVersionLabel.Length
        && header[MimeVersionLabel.Length] is ':' or ';'
        && header.StartsWith(MimeVersionLabel, StringComparison.OrdinalIgnoreCase);
}
