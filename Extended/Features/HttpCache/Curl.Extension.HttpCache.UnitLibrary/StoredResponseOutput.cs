using System.Globalization;
using System.Text;

namespace Curl.Extension.HttpCache;

/// <summary>
/// Writes a stored response to a transfer's outputs as curl's handler would have written it: the status
/// line and header fields to the header output (which is the <c>-D</c> stream, or a tee of it and <c>-i</c>'s, so once
/// is enough), the body to the body output, with <c>-f</c>, <c>--max-filesize</c> and <c>--fail-with-body</c> applied
/// (ADR-1740).
/// </summary>
internal static class StoredResponseOutput
{
    private const int FirstErrorStatus = 400;

    /// <summary>Writes <paramref name="stored" /> to <paramref name="context" />'s outputs.</summary>
    /// <returns>
    /// The transfer's result, with no report: success, exit 22 under <c>-f</c> (no body) or <c>--fail-with-body</c> for a
    /// status of 400 or above, or exit 63 for a body over <c>--max-filesize</c> (none of it when the stored
    /// <c>Content-Length</c> says so, else the bytes up to the limit); and the number of header bytes written.
    /// </returns>
    public static async Task<(TransferResult Result, long HeadLength)> WriteAsync(StoredResponse stored, ITransferContext context)
    {
        var head = Encoding.Latin1.GetBytes(
            stored.StatusLine + "\r\n" + string.Concat(stored.Headers.Select(field => field.Key + ": " + field.Value + "\r\n")) + "\r\n");
        await WriteIfGivenAsync(context.HeaderOutput, head, context.CancellationToken);
        var limit = context.MaxFileSize is > 0 ? context.MaxFileSize.Value : long.MaxValue;
        var result = RefusalBeforeBody(stored, context.Http!.Fail, limit) ?? await WriteBodyAsync(stored, context, limit);
        return (result, head.Length);
    }

    /// <summary>Writes <paramref name="bytes" /> to <paramref name="output" /> when there is one.</summary>
    public static async Task WriteIfGivenAsync(Stream? output, byte[] bytes, CancellationToken cancellationToken)
    {
        if (output is not null)
        {
            await output.WriteAsync(bytes, cancellationToken);
        }
    }

    /// <summary>
    /// The status line of the last response in the header bytes curl's handler wrote, such as
    /// <c>HTTP/1.1 200 OK</c>; <c>HTTP/1.1</c> and <paramref name="statusCode" /> when they hold none.
    /// </summary>
    public static string StatusLineIn(byte[] headerBytes, int statusCode) =>
        Encoding.Latin1.GetString(headerBytes)
            .Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .LastOrDefault(line => line.StartsWith("HTTP/", StringComparison.Ordinal))
        ?? "HTTP/1.1 " + statusCode;

    /// <summary>The failure that leaves the body unwritten, or <see langword="null" />; <c>-f</c> comes first, as in curl.</summary>
    private static TransferResult? RefusalBeforeBody(StoredResponse stored, HttpFailMode fail, long limit)
    {
        if (fail == HttpFailMode.Fail && stored.StatusCode >= FirstErrorStatus)
        {
            return TransferResult.Failure(CurlExitCode.HttpReturnedError, StatusErrorMessage(stored.StatusCode));
        }

        return long.TryParse(HttpHeaderValues.FindFirst(stored.Headers, "Content-Length"), NumberStyles.None, CultureInfo.InvariantCulture, out var length) && length > limit
            ? TransferResult.Failure(CurlExitCode.FilesizeExceeded, "Maximum file size exceeded")
            : null;
    }

    private static async Task<TransferResult> WriteBodyAsync(StoredResponse stored, ITransferContext context, long limit)
    {
        var length = (int)Math.Min(stored.Body.Length, limit);
        await context.Output.WriteAsync(stored.Body.AsMemory(0, length), context.CancellationToken);
        if (length < stored.Body.Length)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"Exceeded the maximum allowed file size ({limit}) with {length} bytes");
            return TransferResult.Failure(CurlExitCode.FilesizeExceeded, message, length);
        }

        return context.Http!.Fail == HttpFailMode.FailWithBody && stored.StatusCode >= FirstErrorStatus
            ? TransferResult.Failure(CurlExitCode.HttpReturnedError, StatusErrorMessage(stored.StatusCode), length)
                with
            { WriteOutErrorMessage = "HTTP response code said error" }
            : TransferResult.Success(length);
    }

    private static string StatusErrorMessage(int statusCode) =>
        string.Create(CultureInfo.InvariantCulture, $"The requested URL returned error: {statusCode}");
}
