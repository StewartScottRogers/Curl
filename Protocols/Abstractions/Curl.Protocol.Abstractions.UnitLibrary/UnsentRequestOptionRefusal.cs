namespace Curl.Protocol.Abstractions;

/// <summary>
/// Refuses <c>-z</c>/<c>--time-cond</c>, <c>-b</c>/<c>--cookie</c>, <c>-A</c>/<c>--user-agent</c> and
/// <c>-e</c>/<c>--referer</c> for a cloud-storage scheme whose requests are built and signed from the URL alone, so an
/// option a script asks for is never silently dropped (EXT-170), as <see cref="RequestHeaderOptionRefusal"/> does for <c>-H</c>.
/// </summary>
public static class UnsentRequestOptionRefusal
{
    /// <summary>
    /// Gives why <paramref name="context"/> asks for an option its scheme cannot send, naming the option, or
    /// <see langword="null"/> when it carries none.
    /// </summary>
    /// <param name="context">The transfer, whose time condition, cookies, user agent and referer are read.</param>
    /// <returns>The refusal's message, or <see langword="null"/>.</returns>
    public static string? RefusalOf(ITransferContext context) =>
        (context.TimeCondition is not null ? "-z/--time-cond" : HttpOptionOf(context.Http)) is { } option
            ? $"{context.Url.Scheme}:// does not support {option}; it signs its own request and sends no conditional, cookie, user-agent or referer header"
            : null;

    private static string? HttpOptionOf(HttpRequestOptions? http) =>
        http is null ? null : CookieOptionOf(http) ?? UserAgentOptionOf(http) ?? RefererOptionOf(http);

    private static string? CookieOptionOf(HttpRequestOptions http) =>
        !string.IsNullOrEmpty(http.CookieStrings) || http.HasCookieFiles ? "-b/--cookie" : null;

    private static string? UserAgentOptionOf(HttpRequestOptions http) =>
        http.UserAgent is not null ? "-A/--user-agent" : null;

    private static string? RefererOptionOf(HttpRequestOptions http) =>
        http.Referer is not null || http.AutoReferer ? "-e/--referer" : null;
}
