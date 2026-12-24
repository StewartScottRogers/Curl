namespace Curl.Protocol.Abstractions;

/// <summary>
/// Refuses <c>-z</c>/<c>--time-cond</c>, <c>-b</c>/<c>--cookie</c>, <c>-A</c>/<c>--user-agent</c> and
/// <c>-e</c>/<c>--referer</c> for a cloud-storage scheme whose requests are built and signed from the URL alone, so an
/// option a script asks for is never silently dropped (EXT-170), as <see cref="RequestHeaderOptionRefusal"/> does for <c>-H</c>.
/// An empty user agent, which asks for no <c>User-Agent</c> line, is not refused (BL-6547).
/// Also refuses <c>-a</c>/<c>--append</c> on an upload, which these schemes can only send as a replacement of the whole
/// object (EXT-231, ADR-1699); without <c>-T</c> there is nothing to append, so the option is let through.
/// Also refuses <c>--compressed</c>, since these schemes write a stored body as it is and decode no
/// <c>Content-Encoding</c> (EXT-286, ADR-1900).
/// </summary>
public static class UnsentRequestOptionRefusal
{
    /// <summary>
    /// Gives why <paramref name="context"/> asks for an option its scheme cannot send, naming the option, or
    /// <see langword="null"/> when it carries none.
    /// </summary>
    /// <param name="context">The transfer, whose append flag, upload, compression option, time condition, cookies, user agent and referer are read.</param>
    /// <returns>The refusal's message, or <see langword="null"/>.</returns>
    public static string? RefusalOf(ITransferContext context) =>
        AppendRefusalOf(context) ?? CompressedRefusalOf(context) ?? HeaderOptionRefusalOf(context);

    private static string? CompressedRefusalOf(ITransferContext context) =>
        context.Http is { Compressed: true }
            ? $"{context.Url.Scheme}:// does not support --compressed; it writes the object's bytes as stored and decodes no Content-Encoding"
            : null;

    private static string? AppendRefusalOf(ITransferContext context) =>
        context.Append && context.Upload is not null
            ? $"{context.Url.Scheme}:// does not support -a/--append; an upload replaces the whole object"
            : null;

    private static string? HeaderOptionRefusalOf(ITransferContext context) =>
        (context.TimeCondition is not null ? "-z/--time-cond" : HttpOptionOf(context.Http)) is { } option
            ? $"{context.Url.Scheme}:// does not support {option}; it signs its own request and sends no conditional, cookie, user-agent or referer header"
            : null;

    private static string? HttpOptionOf(HttpRequestOptions? http) =>
        http is null ? null : CookieOptionOf(http) ?? UserAgentOptionOf(http) ?? RefererOptionOf(http);

    private static string? CookieOptionOf(HttpRequestOptions http) =>
        !string.IsNullOrEmpty(http.CookieStrings) || http.HasCookieFiles ? "-b/--cookie" : null;

    // An empty user agent asks for no User-Agent line, which these schemes never send anyway; the engine gives one to
    // every API, libcurl and MCP transfer that sets none, so only a non-empty one is refused (BL-6547, ADR-1557).
    private static string? UserAgentOptionOf(HttpRequestOptions http) =>
        !string.IsNullOrEmpty(http.UserAgent) ? "-A/--user-agent" : null;

    private static string? RefererOptionOf(HttpRequestOptions http) =>
        http.Referer is not null || http.AutoReferer ? "-e/--referer" : null;
}
