using System.Globalization;
using System.Text;

namespace Curl.Extension.SegmentedDownload;

/// <summary>
/// The response a joined download reports: the first segment's, rewritten as the whole resource's. Its status is 200,
/// its <c>Content-Length</c> the complete length, and it has no <c>Content-Range</c> or <c>Content-Digest</c>, which
/// describe one part (EXT-335).
/// </summary>
internal static class WholeResourceResponse
{
    private const string ContentLength = "Content-Length";

    private static readonly string[] OfOnePart = ["Content-Range", "Content-Digest"];

    /// <summary>The whole resource's response, with no body, from the segment that started at byte 0.</summary>
    /// <param name="first">The first segment's response.</param>
    /// <param name="completeLength">The resource's length in bytes.</param>
    public static CapturedResponse Of(CapturedResponse first, long completeLength)
    {
        var length = completeLength.ToString(CultureInfo.InvariantCulture);
        var head = WholeHead(first.Headers, length);
        var report = first.Result.Report!;
        var result = first.Result with
        {
            Report = report with
            {
                ResponseCode = 200,
                ResponseHeaders = WholeFields(report.ResponseHeaders, length),
                HeaderSize = report.HeaderSize + head.Length - first.Headers.Length,
                DownloadSize = completeLength,
                DeliveredSize = null,
            },
        };
        return first with { Result = result, Headers = head, DumpedHeaders = WholeHead(first.DumpedHeaders, length) };
    }

    private static IReadOnlyList<KeyValuePair<string, string>> WholeFields(IReadOnlyList<KeyValuePair<string, string>> fields, string length) =>
        [.. fields
            .Where(field => !IsOfOnePart(field.Key))
            .Select(field => field.Key.Equals(ContentLength, StringComparison.OrdinalIgnoreCase) ? new(field.Key, length) : field)];

    // Only the last response of the head is the part's: an earlier one (a 401 answered, a 100) is left as it came.
    private static byte[] WholeHead(byte[] head, string length)
    {
        var lines = Encoding.Latin1.GetString(head).Split('\n').ToList();
        var status = lines.FindLastIndex(line => line.StartsWith("HTTP/", StringComparison.Ordinal));
        if (status < 0)
        {
            return head;
        }

        var whole = lines.Take(status)
            .Append(lines[status].Replace("206 Partial Content", "200 OK", StringComparison.Ordinal).Replace(" 206", " 200", StringComparison.Ordinal))
            .Concat(lines.Skip(status + 1)
                .Where(line => !IsOfOnePart(NameOf(line)))
                .Select(line => NameOf(line).Equals(ContentLength, StringComparison.OrdinalIgnoreCase) ? line[..(ContentLength.Length + 1)] + " " + length + "\r" : line));
        return Encoding.Latin1.GetBytes(string.Join('\n', whole));
    }

    private static string NameOf(string line) => line.Split(':', 2)[0];

    private static bool IsOfOnePart(string name) => OfOnePart.Contains(name, StringComparer.OrdinalIgnoreCase);
}
