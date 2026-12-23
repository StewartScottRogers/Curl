using System.Text;
using Curl.Authentication;
using Curl.Http2;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extension.WebSocketExtendedConnect.Option;

/// <summary>
/// The header fields curl's options add to the extended CONNECT (ADR-1812): <c>authorization</c> from
/// <c>--oauth2-bearer</c> (Bearer) or else <c>-u</c> (Basic), <c>user-agent</c> from <c>-A</c> or curl's own, <c>referer</c>
/// from <c>-e</c> and <c>cookie</c> from <c>-b name=value</c>, then each <c>-H</c> value, which replaces curl's own field of
/// its name; and the options the request cannot carry, which are refused instead of dropped.
/// </summary>
internal static class ExtendedConnectOptionFields
{
    /// <summary>The <c>user-agent</c> sent when <c>-A</c> is not given.</summary>
    internal const string DefaultUserAgent = "curl/8.24.0";

    private const string HostName = "host";

    /// <summary>
    /// The names a <c>-H</c> value never sends: <c>host</c>, which gives <c>:authority</c> instead (<see cref="AuthorityOf" />),
    /// the connection-specific fields HTTP/2 and HTTP/3 forbid (RFC 9113 section 8.2.2), and <c>sec-websocket-key</c>, which
    /// extended CONNECT does without (RFC 8441 section 5).
    /// </summary>
    private static readonly HashSet<string> NeverSent =
        [HostName, "connection", "keep-alive", "proxy-connection", "transfer-encoding", "upgrade", "te", "sec-websocket-key"];

    /// <summary>Each option the extended CONNECT cannot carry, in the order it is checked, with the words its refusal names it by.</summary>
    private static readonly (Func<ITransferContext, HttpRequestOptions, bool> Applies, string Refused)[] Refusals =
    [
        ((context, _) => context.Upload is not null, "an upload (-T) or --ws-subprotocol's messages"),
        ((context, http) => http.Body is not null && context.PostData is null, "a form (-F)"),
        ((context, _) => context.NoBody, "a HEAD request (-I)"),
        ((_, http) => http.CustomMethod is not null, "another method (-X)"),
        ((context, _) => context.RangeText is not null || context.ResumeFrom > 0, "a range or resumed transfer (-r, -C)"),
        ((context, _) => context.TimeCondition is not null, "a time condition (-z)"),
        ((_, http) => http.HasCookieFiles || http.MaySendStoredCookies, "the cookies of a cookie file or jar (-b <file>, -c)"),
        ((_, http) => http.AwsSigV4 is not null || http.HttpSignature is not null, "a signed request (--aws-sigv4, --httpsig-*)"),
        ((context, http) => context.Credentials is not null && http.BearerToken is null && http.AuthSchemes != HttpAuthSchemes.Basic, "-u credentials for a scheme other than Basic (--digest, --ntlm, --negotiate, --anyauth)"),
    ];

    /// <summary>Gives why <paramref name="context" /> cannot be sent as an extended CONNECT, naming the option.</summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The message the transfer is refused with, or <see langword="null" /> when the request carries all it asks for.</returns>
    internal static string? RefusalOf(ITransferContext context)
    {
        HttpRequestOptions http = HttpOf(context);
        return Array.Find(Refusals, refusal => refusal.Applies(context, http)).Refused is { } refused
            ? $"--ws-extended-connect cannot send {refused}"
            : null;
    }

    /// <summary>Gives the fields the options add, names in lower case, in the order they are sent.</summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The fields.</returns>
    internal static IReadOnlyList<HeaderField> Of(ITransferContext context)
    {
        HttpRequestOptions http = HttpOf(context);
        (string Name, string? Value)[] custom = [.. http.Headers.Select(line => CustomField(line, http))];
        (string Name, string? Value)[] own =
        [
            ("authorization", AuthorizationOf(context, http)),
            ("user-agent", http.UserAgent ?? DefaultUserAgent),
            ("referer", http.Referer),
            ("cookie", http.CookieStrings),
        ];
        return
        [
            .. own.Where(field => !string.IsNullOrEmpty(field.Value) && !custom.Any(given => given.Name == field.Name)).Select(field => new HeaderField(field.Name, WireText(field.Value!, http))),
            .. custom.Where(IsSent).Select(field => new HeaderField(field.Name, field.Value!)),
        ];
    }

    /// <summary>Gives the <c>:authority</c>: the <c>-H</c> <c>Host</c> value, or the URL's host with any non-default port.</summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The authority.</returns>
    internal static string AuthorityOf(ITransferContext context)
    {
        HttpRequestOptions http = HttpOf(context);
        string? given = http.Headers.Select(line => CustomField(line, http)).FirstOrDefault(field => field.Name == HostName).Value;
        CurlUrl url = context.Url;
        string own = url.IsDefaultPort ? url.Host : $"{url.Host}:{url.Port}";
        return string.IsNullOrEmpty(given) ? own : given;
    }

    private static HttpRequestOptions HttpOf(ITransferContext context) => context.Http ?? new HttpRequestOptions();

    private static bool IsSent((string Name, string? Value) field) =>
        field is { Value: not null, Name.Length: > 0 } && !NeverSent.Contains(field.Name);

    /// <summary>
    /// Reads a <c>-H</c> value's first line: <c>Name: value</c>, <c>Name;</c> for an empty value, or <c>Name:</c>, whose value is
    /// <see langword="null" />, to leave curl's own field out. Text that is none of them names nothing.
    /// </summary>
    private static (string Name, string? Value) CustomField(string header, HttpRequestOptions http)
    {
        string line = WireText(header.Split('\r', '\n')[0], http);
        int colon = line.IndexOf(':', StringComparison.Ordinal);
        if (colon >= 0)
        {
            string value = line[(colon + 1)..].Trim(' ', '\t');
            return (line[..colon].ToLowerInvariant(), value.Length == 0 ? null : value);
        }

        return line.EndsWith(';') ? (line[..^1].ToLowerInvariant(), string.Empty) : (string.Empty, null);
    }

    private static string? AuthorizationOf(ITransferContext context, HttpRequestOptions http)
    {
        if (http.BearerToken is { } token)
        {
            return "Bearer " + token;
        }

        return context.Credentials is { } credentials
            ? "Basic " + Convert.ToBase64String(CredentialEncoding.CommandLineText.GetBytes($"{credentials.UserName}:{credentials.Password}"))
            : null;
    }

    /// <summary>Text as its bytes in the encoding the command line reached curl in, one character per byte, as <see cref="HeaderField" /> holds it.</summary>
    private static string WireText(string text, HttpRequestOptions http) =>
        Encoding.Latin1.GetString(http.CommandLineTextEncoding.GetBytes(text));
}
