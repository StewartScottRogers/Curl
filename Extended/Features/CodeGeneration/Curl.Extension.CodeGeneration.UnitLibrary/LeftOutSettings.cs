namespace Curl.Extension.CodeGeneration;

/// <summary>
/// The request settings the generated code does not reproduce (ADR-2008): one sentence for each the command line gave,
/// and one for all that a transfer does not show, so that no option is lost without a word.
/// </summary>
internal static class LeftOutSettings
{
    /// <summary>Written once in every file: the settings a transfer hook cannot see, so cannot name one by one.</summary>
    internal const string UnseenSettings =
        "TLS options (-k, --cacert, --cert), cookie jars (-c), --hsts and --alt-svc caches, name and address choices (--resolve, --connect-to, --interface) "
        + "and retries (--retry) are not reproduced by this code.";

    private static readonly (string Sentence, Func<ITransferContext, HttpRequestOptions, bool> IsGiven)[] Settings =
    [
        ("curl sends this through a proxy (-x, --proxy-header); this code sets none.", (context, http) => context.Proxy is not null || http.ForwardProxy is not null),
        ("curl gives up after --connect-timeout or -m; this code sets no timeout.", (context, _) => context.ConnectTimeout is not null || context.MaxTime is not null),
        ("curl refuses a response larger than --max-filesize; this code does not.", (context, _) => context.MaxFileSize is not null),
        ("curl changes line endings in the body (--crlf); this code sends it as read.", (context, _) => context.ConvertLineEndings),
        ("curl asks for this HTTP version (--http1.0, --http2, --http3); this code uses its own default.", (_, http) => http.Version != HttpVersionPreference.Http11),
        ("curl connects over a Unix socket (--unix-socket); this code connects to the URL's host.", (_, http) => http.OverUnixSocket),
        ("curl sends another request target (--request-target); this code sends the URL's path.", (_, http) => http.RequestTarget is not null),
        ("curl fails on an HTTP error status (-f, --fail-with-body); this code does not.", (_, http) => http.Fail != HttpFailMode.None),
        ("curl limits its speed (--limit-rate); this code does not.", (_, http) => http.SendBytesPerSecond is not null || http.ReceiveBytesPerSecond is not null),
        ("curl asks for a compressed transfer coding (--tr-encoding); this code does not.", (_, http) => http.TransferEncoding),
        ("curl keeps credentials on a redirect to another host (--location-trusted); this code does not.", (_, http) => http.SendsCredentialsToOtherOrigins),
        ("curl sets Referer as it follows redirects (-e \";auto\"); this code does not.", (_, http) => http.AutoReferer),
        ("curl limits the schemes a redirect may use (--proto-redir); this code does not.", (_, http) => http.AllowedRedirectSchemes is not null),
        ("curl reads the response differently (--raw, --ignore-content-length, --http0.9, --http200-aliases); this code does not.", (_, http) => ReadsTheResponseDifferently(http)),
        ("curl uses its own connection timing (--expect100-timeout, --happy-eyeballs-timeout-ms); this code does not.", (_, http) => HasOwnTiming(http)),
    ];

    private static bool ReadsTheResponseDifferently(HttpRequestOptions http) =>
        http.PassesContentCoding || http.PassesTransferCoding || http.IgnoreContentLength || http.AllowHttp09Reply || http.Http200Aliases.Count > 0;

    private static bool HasOwnTiming(HttpRequestOptions http) =>
        http.ContinueWait != HttpRequestOptions.DefaultContinueWait || http.HappyEyeballsTimeout != new HttpRequestOptions().HappyEyeballsTimeout;

    /// <summary>Gives the sentences for a transfer's settings, in a fixed order.</summary>
    /// <param name="context">The transfer.</param>
    /// <param name="http">Its HTTP options.</param>
    /// <returns>One sentence for each setting given.</returns>
    internal static IEnumerable<string> Of(ITransferContext context, HttpRequestOptions http) =>
        Settings.Where(setting => setting.IsGiven(context, http)).Select(setting => setting.Sentence);
}
