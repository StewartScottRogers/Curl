using Curl.Protocol.Abstractions;

namespace Curl.Extension.CompressionDictionary;

/// <summary>
/// Decides which transfers the <c>--compression-dictionary</c> hook takes part in: an HTTP or HTTPS request for a
/// whole body (no <c>-I</c>, range or resume), and among those the ones it may advertise a dictionary on. A dictionary
/// is offered and stored only over <c>https</c> (RFC 9842 section 8, ADR-1935); an <c>http</c> request takes part only
/// so that the <c>https</c> response <c>-L</c> may lead it to is stored.
/// </summary>
internal static class DictionaryTransferRequest
{
    /// <summary>The request URL of a transfer the hook takes part in; <see langword="null" /> when it takes no part.</summary>
    public static Uri? TargetUriOf(ITransferContext context) =>
        AsksForAWholeBody(context) && IsHttp(context.Url) ? TargetUri(context.Url) : null;

    private static bool AsksForAWholeBody(ITransferContext context) =>
        context is { Http: not null, NoBody: false, Range: null, ResumeFrom: null };

    private static bool IsHttp(CurlUrl url) => url.Scheme is "http" or "https";

    /// <summary>Whether a dictionary may be stored from a response of <paramref name="url" />: only an <c>https</c> one, loopback included.</summary>
    public static bool MayStore(Uri url) => url.Scheme == Uri.UriSchemeHttps;

    /// <summary>
    /// Whether the hook may add the dictionary codings to <c>Accept-Encoding</c>: only on an <c>https</c> request, and
    /// not when <c>-H</c> already names the codings, nor when <c>--compressed</c> is given with content decoding turned off (<c>--raw</c>), which asks for the
    /// body as the server encoded it.
    /// </summary>
    public static bool MayAdvertise(ITransferContext context) =>
        context.Url.Scheme == "https"
        && context.Http is { } http
        && !(http.Compressed && http.PassesContentCoding)
        && !http.Headers.Any(line => line.StartsWith("Accept-Encoding:", StringComparison.OrdinalIgnoreCase));

    /// <summary>The value of the response's first <paramref name="name" /> field; <see langword="null" /> when it has none.</summary>
    public static string? ResponseFieldOf(TransferResult result, string name) => ResponseFieldsOf(result, name).FirstOrDefault();

    /// <summary>The values of every <paramref name="name" /> field of the response, in order.</summary>
    public static IEnumerable<string> ResponseFieldsOf(TransferResult result, string name) =>
        (result.Report?.ResponseHeaders ?? []).Where(field => field.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(field => field.Value);

    private static Uri? TargetUri(CurlUrl url)
    {
        var port = url.IsDefaultPort ? string.Empty : ":" + url.Port;
        var query = url.Query is null ? string.Empty : "?" + url.Query;
        // A URL System.Uri cannot hold leaves uri null, so the transfer runs without dictionaries.
        _ = Uri.TryCreate(url.Scheme + "://" + url.Host + port + url.AbsolutePath + query, UriKind.Absolute, out var uri);
        return uri;
    }
}
