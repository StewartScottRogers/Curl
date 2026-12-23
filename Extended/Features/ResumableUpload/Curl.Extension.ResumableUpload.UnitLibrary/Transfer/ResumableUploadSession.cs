using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extension.ResumableUpload.Transfer;

/// <summary>
/// Sends a resumable upload's requests through the rest of curl's transfer (the later hooks and curl's handler), so
/// <c>-v</c>, <c>--trace</c>, <c>--har</c>, <c>--record</c>, authentication, TLS and the proxy see each one as they see
/// any other request (EXT-119, ADR-1379).
/// </summary>
/// <param name="context">The transfer.</param>
/// <param name="next">The rest of curl's transfer.</param>
/// <param name="origin">The transfer's URL: a request to another origin (scheme, host or port) gets no <c>Authorization</c>, <c>Cookie</c> or <c>Proxy-Authorization</c> from <c>-H</c>, <c>-u</c>, <c>--oauth2-bearer</c> or <c>-b</c>, as curl drops them on a cross-origin redirect.</param>
internal sealed class ResumableUploadSession(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next, Uri origin)
{
    /// <summary>
    /// The exit codes meaning the connection or the request's stream broke, so the upload can go on from the server's
    /// offset (ADR-1398, ADR-1399): 52 (nothing received), 55 and 56 (sending or receiving broke), 92 (the server reset
    /// the HTTP/2 stream), 16 (the HTTP/2 connection closed before the final response head, or failed on a framing or
    /// protocol error), 95 (the HTTP/3 request stream was reset before any response body byte, closed before the final
    /// response head, or carried a response head without a valid status) and 18 (the response was cut off part-way).
    /// </summary>
    private static readonly CurlExitCode[] ConnectionBreaks =
    [
        CurlExitCode.GotNothing,
        CurlExitCode.SendError,
        CurlExitCode.RecvError,
        CurlExitCode.Http2Stream,
        CurlExitCode.Http2,
        CurlExitCode.Http3,
        CurlExitCode.PartialFile,
    ];

    /// <summary>
    /// Sends one request and reads its final response whole. A request with content is not sent again by curl's handler
    /// when its reused connection dies: the server may hold some of it, so only a retrieved offset may follow (ADR-1685).
    /// </summary>
    /// <param name="method">The request method.</param>
    /// <param name="uri">Where the request goes.</param>
    /// <param name="headers">The flow's header fields; <c>-H</c>'s follow, except one naming a flow field or <c>Content-Length</c>, and, on a request without a body, <c>Transfer-Encoding</c>.</param>
    /// <param name="body">The whole upload, seekable, or <see langword="null" /> for a request without a body.</param>
    /// <param name="offset">Where in <paramref name="body" /> the request's content starts.</param>
    /// <param name="end">Where in <paramref name="body" /> the request's content ends; <see langword="null" /> for its end.</param>
    /// <param name="probeHeaders">The flow's header fields for the empty authentication probe curl's handler may send before the content, <c>-H</c>'s following as for <paramref name="headers" />; <see langword="null" /> to probe with <paramref name="headers" />.</param>
    /// <returns>The request and its final response.</returns>
    /// <exception cref="ResumableUploadTransferException">The transfer failed; a connection that broke or answered nothing can be resumed.</exception>
    public async Task<ResumableUploadExchange> SendAsync(
        string method,
        Uri uri,
        IReadOnlyList<KeyValuePair<string, string>> headers,
        Stream? body = null,
        long offset = 0,
        IReadOnlyList<KeyValuePair<string, string>>? probeHeaders = null,
        long? end = null)
    {
        var output = new MemoryStream();
        var head = new MemoryStream();
        var content = body is null ? null : ContentOf(body, offset, end);
        var result = await next(RequestFor(method, uri, headers, probeHeaders, content, output, head));
        if (result.ExitCode != CurlExitCode.Ok)
        {
            throw new ResumableUploadTransferException(result.ExitCode, result.ErrorMessage ?? string.Empty, CanResume(result.ExitCode));
        }

        return ExchangeOf(method, uri, result.Report, head, output);
    }

    /// <summary>
    /// The request's content: <paramref name="body" /> from <paramref name="offset" /> to <paramref name="end" />. A body that cannot move there - a
    /// library caller's read callback rewound only by <c>CURLOPT_IOCTLFUNCTION</c>, or whose seek callback fails - ends
    /// the upload with exit 65 and the body's own message, as libcurl's <c>CURLE_SEND_FAIL_REWIND</c> does (BL-6731).
    /// </summary>
    /// <param name="body">The whole upload.</param>
    /// <param name="offset">Where the content starts.</param>
    /// <param name="end">Where the content ends; <see langword="null" /> for the body's end.</param>
    /// <returns>The content.</returns>
    /// <exception cref="ResumableUploadTransferException">The body could not move to <paramref name="offset" />.</exception>
    private static UploadRemainderStream ContentOf(Stream body, long offset, long? end)
    {
        try
        {
            return new UploadRemainderStream(body, offset, end);
        }
        catch (IOException exception)
        {
            throw new ResumableUploadTransferException(CurlExitCode.SendFailRewind, exception.Message, canResume: false);
        }
    }

    private ResumableUploadExchange ExchangeOf(string method, Uri uri, TransferReport? report, MemoryStream head, MemoryStream output) =>
        new(method, uri, report?.ResponseCode ?? 0, report?.ResponseHeaders ?? [], head.ToArray(), output.ToArray()) { Redirect = RedirectToFollow(report) };

    private TransferReport? RedirectToFollow(TransferReport? report) =>
        context.Http is { FollowRedirects: true } && IsRedirect(report) ? report : null;

    private static bool IsRedirect(TransferReport? report) => report is { ResponseCode: >= 300 and < 400, RedirectUrl: not null };

    private ResumableUploadRequestContext RequestFor(
        string method,
        Uri uri,
        IReadOnlyList<KeyValuePair<string, string>> headers,
        IReadOnlyList<KeyValuePair<string, string>>? probeHeaders,
        Stream? content,
        Stream output,
        Stream head)
    {
        var sameOrigin = SameOrigin(uri);
        return new ResumableUploadRequestContext(
            context,
            CurlUrl.Parse(uri.AbsoluteUri, pathAsIs: true),
            HttpFor(method, headers, probeHeaders, content is not null, sameOrigin),
            content,
            method == "HEAD",
            output,
            head,
            sameOrigin ? context.Credentials : null);
    }

    private static bool CanResume(CurlExitCode exitCode) => ConnectionBreaks.Contains(exitCode);

    private HttpRequestOptions HttpFor(
        string method, IReadOnlyList<KeyValuePair<string, string>> own, IReadOnlyList<KeyValuePair<string, string>>? probe, bool hasContent, bool sameOrigin)
    {
        var http = context.Http ?? new HttpRequestOptions();
        return http with
        {
            CustomMethod = method == "HEAD" ? null : method,
            Headers = HeaderLines(http, own, hasContent, sameOrigin),
            AuthProbeHeaders = probe is null ? null : HeaderLines(http, probe, hasContent, sameOrigin),
            Body = null,
            RequestTarget = null,
            Fail = HttpFailMode.None,
            ResendsOnDeadReusedConnection = !hasContent,
            BearerToken = sameOrigin ? http.BearerToken : null,
            SendsCookieStrings = sameOrigin && http.SendsCookieStrings,
        };
    }

    private static List<string> HeaderLines(HttpRequestOptions http, IReadOnlyList<KeyValuePair<string, string>> own, bool hasContent, bool sameOrigin) =>
        [.. own.Select(field => $"{field.Key}: {field.Value}"), .. http.Headers.Where(line => IsSent(line, own, hasContent, sameOrigin))];

    private static bool IsSent(string line, IReadOnlyList<KeyValuePair<string, string>> own, bool hasContent, bool sameOrigin)
    {
        var colon = line.IndexOf(':');
        var name = (colon < 0 ? line : line[..colon]).Trim();
        return !IsReplaced(name, own, hasContent) && (sameOrigin || !IsCredential(name));
    }

    private static bool IsReplaced(string name, IReadOnlyList<KeyValuePair<string, string>> own, bool hasContent) =>
        name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
        || (!hasContent && name.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
        || own.Any(field => field.Key.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static bool IsCredential(string name) =>
        name.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Cookie", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Proxy-Authorization", StringComparison.OrdinalIgnoreCase);

    private bool SameOrigin(Uri uri) =>
        uri.Scheme == origin.Scheme && uri.Port == origin.Port && string.Equals(uri.IdnHost, origin.IdnHost, StringComparison.OrdinalIgnoreCase);
}
