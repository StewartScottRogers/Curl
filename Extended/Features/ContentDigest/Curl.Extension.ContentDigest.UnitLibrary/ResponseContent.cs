using System.Globalization;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.ContentDigest;

/// <summary>
/// Tells, from a finished HTTP response, whether its content reached the output, and whether that content is the whole
/// representation: a digest can only be compared with bytes the hook has seen.
/// </summary>
internal static class ResponseContent
{
    private const int PartialContent = 206;

    private const int NotModified = 304;

    private const int RangeNotSatisfiable = 416;

    /// <summary>
    /// Tells whether curl gave none of the response's content to the output: a response with no content (<c>-I</c>, 304, or a
    /// <c>-z</c> condition not met, which is reported as 304), a redirect <c>-L</c> follows, or the answer to a <c>-C</c> download
    /// that already has every byte.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <param name="http">Its HTTP options.</param>
    /// <param name="report">What the response was.</param>
    /// <param name="bytesReceived">The content bytes that reached the hook.</param>
    /// <returns><see langword="true" /> when there is nothing to compare a digest with.</returns>
    internal static bool IsUndelivered(ITransferContext context, HttpRequestOptions http, TransferReport report, long bytesReceived) =>
        context.NoBody || report.ResponseCode == NotModified || IsFollowedRedirect(http, report) || (bytesReceived == 0 && IsResumeAlreadyComplete(context, http, report));

    /// <summary>Tells whether the response carries the whole representation, which <c>Repr-Digest</c> covers (RFC 9530 §3): any but a 206, or a 206 whose <c>Content-Range</c> is all of it.</summary>
    /// <param name="report">What the response was.</param>
    /// <returns><see langword="true" /> when the content is the whole representation.</returns>
    internal static bool IsWholeRepresentation(TransferReport report) =>
        report.ResponseCode != PartialContent || IsWholeRange(FieldValueOf(report.ResponseHeaders, "Content-Range") ?? string.Empty);

    /// <summary>Gives a field's value, every line of it joined with commas, or <see langword="null" /> when the response has none.</summary>
    /// <param name="headers">The response's fields.</param>
    /// <param name="name">The field name, any case.</param>
    /// <returns>The value.</returns>
    internal static string? FieldValueOf(IReadOnlyList<KeyValuePair<string, string>> headers, string name)
    {
        var values = headers.Where(header => header.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(header => header.Value).ToList();
        return values.Count == 0 ? null : string.Join(", ", values);
    }

    // The redirect follower runs the hook once per hop, and curl discards the body of a hop it leaves.
    private static bool IsFollowedRedirect(HttpRequestOptions http, TransferReport report) =>
        http.FollowRedirects && report is { ResponseCode: >= 300 and < 400, RedirectUrl: not null };

    // Only a request without a body resumes a download. curl discards a 416's error body, and does not read a whole answer that is as long as the offset.
    private static bool IsResumeAlreadyComplete(ITransferContext context, HttpRequestOptions http, TransferReport report) =>
        context.ResumeFrom.GetValueOrDefault() is > 0 and var offset
        && http.Body is null
        && context.Upload is null
        && (report.ResponseCode == RangeNotSatisfiable || IsWholeAnswerOfLength(report, offset));

    private static bool IsWholeAnswerOfLength(TransferReport report, long length) =>
        FieldValueOf(report.ResponseHeaders, "Content-Range") is null
        && FieldValueOf(report.ResponseHeaders, "Content-Length") == length.ToString(CultureInfo.InvariantCulture);

    // "bytes 0-4/5" (RFC 9110 §14.4): from the first byte to the last.
    private static bool IsWholeRange(string contentRange)
    {
        const string FromTheFirstByte = "bytes 0-";
        var ends = contentRange.StartsWith(FromTheFirstByte, StringComparison.OrdinalIgnoreCase) ? contentRange[FromTheFirstByte.Length..].Split('/') : [];
        return ends.Length == 2
            && long.TryParse(ends[0], NumberStyles.None, CultureInfo.InvariantCulture, out var last)
            && long.TryParse(ends[1], NumberStyles.None, CultureInfo.InvariantCulture, out var length)
            && last == length - 1;
    }
}
