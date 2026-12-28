namespace Curl.Extension.HttpCache;

/// <summary>
/// Decides whether a transfer is a request this cache answers or stores: a plain HTTP GET of the whole
/// resource (RFC 9111 §2), with no body, upload, custom method, <c>HEAD</c>, range, resume or curl's own
/// time condition, and gives its target URI and request header fields.
/// </summary>
internal static class CacheableRequest
{
    /// <summary>
    /// The target URI of a cacheable transfer; <see langword="null" /> when the transfer is not one. A transfer whose cookie
    /// engine is on (a <c>-b</c> cookie file or a <c>-c</c> jar) is not one: the engine chooses which stored cookies the request carries, out of
    /// this hook's sight, so no key could tell one session from another (EXT-210, EXT-289, ADR-1614, ADR-1811).
    /// </summary>
    public static Uri? TargetUriOf(ITransferContext context) =>
        IsHttpScheme(context.Url) && context.Http is { } http && IsCacheable(context, http) ? TargetUri(context.Url) : null;

    private static bool IsCacheable(ITransferContext context, HttpRequestOptions http) =>
        IsPlainGetWithoutStoredCookies(http) && KeepsWhatItReceives(http) && !MayLogInAsTheOperatingSystem(context, http) && SendsNoBody(context) && AsksForTheWholeResource(context);

    /// <summary>The request header fields curl's options and the other hooks give, as name and value pairs.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> HeaderFieldsOf(HttpRequestOptions http) =>
        [.. http.Headers
            .Select(line => line.Split(':', 2))
            .Where(parts => parts.Length == 2)
            .Select(parts => new KeyValuePair<string, string>(parts[0].Trim(), parts[1].Trim()))];

    /// <summary>
    /// The target URI of a transfer that changes state at its target (RFC 9111 §4.4): an HTTP request whose method is not
    /// <c>GET</c>, <c>HEAD</c>, <c>OPTIONS</c> or <c>TRACE</c>, or that sends a body when no method was named;
    /// <see langword="null" /> for any other transfer.
    /// </summary>
    public static Uri? UnsafeTargetUriOf(ITransferContext context) =>
        context.Http is { } http && ChangesState(context, http) ? TargetUri(context.Url) : null;

    private static readonly HashSet<string> SafeMethods = ["GET", "HEAD", "OPTIONS", "TRACE"];

    private static bool ChangesState(ITransferContext context, HttpRequestOptions http) =>
        http.CustomMethod is { } method
            ? !SafeMethods.Contains(method)
            : http.Body is not null || context.PostData is not null || context.PostWithoutData || context.Upload is not null;

    /// <summary>
    /// What the request authenticates with, as one string for <see cref="CacheKey"/> to hash (RFC 9111 §3.5): the
    /// <c>-u</c> credentials, the user information of the URL, an <c>Authorization</c> field, the other request header fields not known to carry none,
    /// the <c>-b name=value</c> cookie strings the request sends, the <c>--oauth2-bearer</c> token
    /// and the <c>--aws-sigv4</c> value, and the other extensions' credential-supplying options
    /// (<see cref="CredentialSupplyingOptions"/>), each labelled so one cannot stand for another; <see langword="null" /> when
    /// the request carries none of them.
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <param name="http">The transfer's HTTP request options.</param>
    /// <param name="optionMaterial">What <see cref="CredentialSupplyingOptions.MaterialOf"/> gave for the option group, or <see langword="null" />.</param>
    public static string? CredentialMaterialOf(ITransferContext context, HttpRequestOptions http, string? optionMaterial = null)
    {
        string?[] material =
        [
            Labelled("credentials", context.Credentials is null ? null : context.Credentials.UserName + ":" + context.Credentials.Password),
            Labelled("url", context.Url.User is null && context.Url.Password is null ? null : context.Url.User + ":" + context.Url.Password),
            Labelled("authorization", HttpHeaderValues.FindFirst(HeaderFieldsOf(http), "Authorization")),
            KeyedHeaderFieldsOf(http),
            Labelled("cookie", CookieStringsSentBy(http)),
            Labelled("bearer", http.BearerToken),
            Labelled("awssigv4", http.AwsSigV4),
            Labelled("options", optionMaterial),
        ];
        var present = material.OfType<string>().ToArray();
        return present.Length == 0 ? null : string.Join('\n', present);
    }

    private static string? Labelled(string label, string? value) => value is null ? null : label + "=" + value;

    /// <summary>
    /// The <c>-b name=value</c> strings this request sends, the same <c>Cookie</c> field a <c>-H</c> would give and keyed as one
    /// (EXT-210, ADR-1614); <see langword="null" /> when there are none or a followed redirect leaves them out.
    /// </summary>
    private static string? CookieStringsSentBy(HttpRequestOptions http) =>
        http is { SendsCookieStrings: true, CookieStrings: { Length: > 0 } cookies } ? cookies : null;

    /// <summary>
    /// Request header fields known to carry no credential: content negotiation, the cache's own directives, connection
    /// management and the client's description of itself. Every other field may be one (<c>X-Api-Key</c>,
    /// <c>Ocp-Apim-Subscription-Key</c>, <c>X-Auth-Token</c>, <c>Cookie</c> and the like), so it is keyed (ADR-1571).
    /// <c>Authorization</c> is keyed under its own label. A <c>DPoP</c> proof is new for every request; the access token and
    /// the <c>--dpop</c> key file are keyed instead (ADR-2002).
    /// </summary>
    private static readonly HashSet<string> UnkeyedHeaderFields = new(
        ["Authorization", "Accept", "Accept-Charset", "Accept-Encoding", "Accept-Language", "Cache-Control", "Pragma",
         "Connection", "Keep-Alive", "TE", "User-Agent", "Referer", "DPoP"],
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// A labelled line (<c>header.&lt;name&gt;=&lt;value&gt;</c>, the name lower-cased) for each request header field not in
    /// <see cref="UnkeyedHeaderFields"/>, ordered by name so the order of <c>-H</c> options does not matter (ADR-1571);
    /// <see langword="null" /> when there is none.
    /// </summary>
    private static string? KeyedHeaderFieldsOf(HttpRequestOptions http)
    {
        var lines = HeaderFieldsOf(http)
            .Where(field => !UnkeyedHeaderFields.Contains(field.Key))
            .Select(field => "header." + field.Key.ToLowerInvariant() + "=" + field.Value)
            .Order(StringComparer.Ordinal)
            .ToArray();
        return lines.Length == 0 ? null : string.Join('\n', lines);
    }

    /// <summary>ADR-1069 scopes the cache to <c>http</c> and <c>https</c>: the storage schemes (<c>s3</c>, <c>gs</c>, <c>az</c>, <c>abfs</c>, <c>abfss</c>, <c>oci</c>) sign their own requests with credentials the key does not hold, so they store nothing (EXT-185).</summary>
    private static bool IsHttpScheme(CurlUrl url) =>
        url.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) || url.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase);

    private static bool IsPlainGetWithoutStoredCookies(HttpRequestOptions http) =>
        http is { CustomMethod: null, Body: null, HasCookieFiles: false, MaySendStoredCookies: false };

    // A content-coded body tap (--content-digest with --compressed) reads the bytes as received, which the cache does not
    // keep, so a hit could not be verified (ADR-2002).
    private static bool KeepsWhatItReceives(HttpRequestOptions http) => http.ContentCodedBodyTap is null;

    // --negotiate and --ntlm may log in with the operating system's ticket (-u :), which no key can name (ADR-2002).
    private static bool MayLogInAsTheOperatingSystem(ITransferContext context, HttpRequestOptions http) =>
        context.Credentials is not null && (http.AuthSchemes & (HttpAuthSchemes.Negotiate | HttpAuthSchemes.Ntlm)) != 0;

    private static bool SendsNoBody(ITransferContext context) =>
        context is { PostData: null, PostWithoutData: false, Upload: null };

    private static bool AsksForTheWholeResource(ITransferContext context) =>
        context is { NoBody: false, Range: null, ResumeFrom: null, TimeCondition: null };

    private static Uri? TargetUri(CurlUrl url)
    {
        var port = url.IsDefaultPort ? string.Empty : ":" + url.Port;
        var query = url.Query is null ? string.Empty : "?" + url.Query;
        // A URL System.Uri cannot hold leaves uri null, so the transfer runs uncached.
        _ = Uri.TryCreate(url.Scheme + "://" + url.Host + port + url.AbsolutePath + query, UriKind.Absolute, out var uri);
        return uri;
    }
}
