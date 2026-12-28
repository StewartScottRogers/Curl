using System.Text;
using Curl.Extension.ObliviousHttp.BinaryHttp;

namespace Curl.Extension.ObliviousHttp.Relay;

/// <summary>
/// Writes the response an Oblivious HTTP response carried as curl writes an HTTP response: the content to the
/// body output, and to <c>-i</c>'s and <c>-D</c>'s outputs an HTTP/1.1 status line with an empty reason phrase
/// (Binary HTTP carries none, RFC 9292 section 3.5.2), the header fields and a blank line.
/// </summary>
internal static class InnerResponseOutput
{
    /// <summary>Writes <paramref name="response" /> to <paramref name="context" />'s outputs and gives the transfer's result.</summary>
    /// <param name="response">The decapsulated response.</param>
    /// <param name="method">The encapsulated request's method, which the result reports.</param>
    /// <param name="context">The transfer.</param>
    public static async Task<TransferResult> WriteAsync(BinaryHttpResponse response, string method, ITransferContext context)
    {
        if (response.StatusCode >= 400 && context.Http!.Fail == HttpFailMode.Fail)
        {
            return TransferResult.Failure(CurlExitCode.HttpReturnedError, ErrorMessageOf(response.StatusCode));
        }

        byte[] head = HeadOf(response);
        await WriteIfGivenAsync(context.HeaderOutput, head, context.CancellationToken);
        await WriteIfGivenAsync(context.DumpHeaderOutput, head, context.CancellationToken);
        await context.Output.WriteAsync(response.Content, context.CancellationToken);
        return ResultOf(response, method, head.Length, context);
    }

    private static byte[] HeadOf(BinaryHttpResponse response) =>
        Encoding.Latin1.GetBytes($"HTTP/1.1 {response.StatusCode} \r\n" + string.Concat(response.Headers.Select(field => $"{field.Name}: {field.Value}\r\n")) + "\r\n");

    private static TransferResult ResultOf(BinaryHttpResponse response, string method, int headerSize, ITransferContext context)
    {
        IReadOnlyList<KeyValuePair<string, string>> headers = [.. response.Headers.Select(field => new KeyValuePair<string, string>(field.Name, field.Value))];
        TransferResult result = response.StatusCode >= 400 && context.Http!.Fail == HttpFailMode.FailWithBody
            ? TransferResult.Failure(CurlExitCode.HttpReturnedError, ErrorMessageOf(response.StatusCode), response.Content.Length)
            : TransferResult.Success(response.Content.Length);
        return result with
        {
            Report = new TransferReport
            {
                ResponseCode = response.StatusCode,
                ResponseHeaders = headers,
                Method = method,
                EffectiveUrl = context.Url.OriginalString,
                ContentType = ValueOf(headers, "content-type"),
                RedirectUrl = RedirectUrlOf(response.StatusCode, ValueOf(headers, "location"), context.Url),
                // The head is written as an HTTP/1.1 one, so that is the version and the size reported (EXT-333).
                HttpVersion = System.Net.HttpVersion.Version11,
                HeaderSize = headerSize,
                DownloadSize = response.Content.Length,
                DeliveredSize = response.Content.Length,
                UploadSize = context.PostData?.Length ?? 0,
            },
        };
    }

    private static string? ValueOf(IReadOnlyList<KeyValuePair<string, string>> headers, string name) =>
        headers.FirstOrDefault(field => string.Equals(field.Key, name, StringComparison.OrdinalIgnoreCase)).Value;

    // What -w '%{redirect_url}' prints: where a 3xx answer points, so a script can tell that it was not followed.
    private static string? RedirectUrlOf(int statusCode, string? location, CurlUrl url) =>
        statusCode is >= 300 and < 400 && location is not null && Uri.TryCreate(new Uri(url.Scheme + "://" + InnerRequest.AuthorityOf(url) + url.AbsolutePath), location, out Uri? target)
            ? target.AbsoluteUri
            : null;

    private static string ErrorMessageOf(int statusCode) => $"The requested URL returned error: {statusCode}";

    private static async Task WriteIfGivenAsync(Stream? output, byte[] bytes, CancellationToken cancellationToken)
    {
        if (output is not null)
        {
            await output.WriteAsync(bytes, cancellationToken);
        }
    }
}
