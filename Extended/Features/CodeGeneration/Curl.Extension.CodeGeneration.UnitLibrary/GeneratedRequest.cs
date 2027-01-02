using System.Net;
using System.Text;

namespace Curl.Extension.CodeGeneration;

/// <summary>
/// One HTTP request as the generated code sends it (ADR-1138): the method and URL curl sends, the request fields the
/// command line gave (with <c>-A</c>, <c>-e</c>, <c>-b</c> strings, the body's <c>Content-Type</c> and the credentials' <c>Authorization</c>
/// among them), the body, and whether redirects are followed and the body decompressed. <c>-z</c>, <c>-r</c> and a
/// download's <c>-C</c> are carried as their request fields; an <c>Authorization</c> field is written only where curl sends one before any challenge, and what
/// is left out is named (ADR-1876).
/// </summary>
/// <param name="Method">The request method.</param>
/// <param name="Url">The URL as sent: scheme, host, port when not the default, path and query, never the fragment.</param>
/// <param name="Headers">The request fields, in command-line order.</param>
/// <param name="Body">The request body, or <see langword="null" /> for none.</param>
/// <param name="FollowRedirects">Whether <c>-L</c> was given.</param>
/// <param name="MaxRedirects">The <c>--max-redirs</c> limit.</param>
/// <param name="Compressed">Whether <c>--compressed</c> was given.</param>
internal sealed record GeneratedRequest(
    string Method,
    string Url,
    IReadOnlyList<KeyValuePair<string, string>> Headers,
    byte[]? Body,
    bool FollowRedirects,
    int MaxRedirects,
    bool Compressed)
{
    /// <summary>Why a request's body is not in the code: it is streamed, and could not be read ahead.</summary>
    internal const string UnwrittenBodyRefusal =
        "curl did not write this code's request body: it is read from standard input or another stream that cannot be read ahead, "
        + "or is larger than 1 MiB. Nothing was sent, because sending the request without its body could empty the remote resource.";

    /// <summary>Why an upload of part of a file is not written.</summary>
    internal const string PartialUploadRefusal =
        "curl did not write this code's request: -C or -r uploads part of a file, which this code does not reproduce. "
        + "Nothing was sent, because sending the whole request instead could overwrite the remote resource.";

    /// <summary>Why <c>-C</c> with a request body is not written: curl itself refuses it with exit 43 and sends nothing.</summary>
    internal const string ResumedBodyRefusal =
        "curl did not write this code's request: it does not resume an HTTP upload (-C with a body), and sends nothing.";

    /// <summary>What a command line with <c>-b</c> cookie files leaves out.</summary>
    internal const string CookieFilesOmission = "the cookies curl reads from -b files are not sent by this code.";

    /// <summary>What a command line whose credentials curl sends only in answer to a challenge leaves out.</summary>
    internal const string ChallengeAuthenticationOmission =
        "curl authenticates by answering the server's challenge (--digest, --ntlm, --negotiate or --anyauth); "
        + "this code does not, so it sends no Authorization field.";

    /// <summary>What a command line that signs its requests leaves out.</summary>
    internal const string SignatureOmission = "curl signs this request (--aws-sigv4 or --httpsig); this code sends it unsigned.";

    /// <summary>What a command line with <c>-z</c> does not reproduce of curl's handling of the response.</summary>
    internal const string TimeConditionCheckOmission =
        "curl also drops a response body whose Last-Modified does not meet -z; this code writes every body.";

    /// <summary>
    /// What a command line that follows redirects with a cookie leaves out: curl keeps the cookie from any other scheme, host
    /// or port, while <c>HttpClient</c> and <c>Invoke-RestMethod</c> send it wherever a redirect leads (EXT-356, ADR-2059).
    /// </summary>
    internal const string CookieRedirectOmission =
        "curl follows redirects (-L) and sends the cookie to no other host; this code would send it there, so it follows no redirect.";

    /// <summary>Gets a value indicating whether curl follows this request's redirects: <c>-L</c> without <c>--max-redirs 0</c>.</summary>
    internal bool FollowsAnyRedirect => FollowRedirects && MaxRedirects != 0;

    /// <summary>Gets a value indicating whether the request has a <c>Cookie</c> field, from <c>-b</c> or <c>-H</c>.</summary>
    internal bool CarriesCookie => Headers.Any(header => header.Key.Equals("Cookie", StringComparison.OrdinalIgnoreCase));

    /// <summary>Gets why the code must send nothing at all, or <see langword="null" /> when it can send this request.</summary>
    internal string? Refusal { get; init; }

    /// <summary>Gets what curl sends that the code does not, one sentence each, written as comments.</summary>
    internal IReadOnlyList<string> Omissions { get; init; } = [];

    /// <summary>The fields HttpClient carries on <c>HttpContent.Headers</c> rather than on the request (HttpContentHeaders).</summary>
    internal static readonly IReadOnlySet<string> ContentFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Allow", "Content-Disposition", "Content-Encoding", "Content-Language", "Content-Length",
        "Content-Location", "Content-MD5", "Content-Range", "Content-Type", "Expires", "Last-Modified",
    };

    /// <summary>Reads the request a transfer sends.</summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The request.</returns>
    internal static GeneratedRequest From(ITransferContext context)
    {
        var http = context.Http ?? new HttpRequestOptions();
        var body = BodyOf(context, http);
        return new GeneratedRequest(
            http.CustomMethod ?? DefaultMethod(context, http),
            UrlOf(context.Url),
            HeadersOf(context, http, body),
            body,
            http.FollowRedirects,
            http.MaxRedirects,
            http.Compressed)
        {
            Refusal = RefusalOf(context, http, body),
            Omissions = OmissionsOf(context, http),
        };
    }

    private static List<string> OmissionsOf(ITransferContext context, HttpRequestOptions http)
    {
        List<string> omissions = [];
        if (http.HasCookieFiles)
        {
            omissions.Add(CookieFilesOmission);
        }

        if (AuthenticationOf(context, http).Omission is { } authentication && !IsGiven(http.Headers, "Authorization"))
        {
            omissions.Add(authentication);
        }

        if (context.TimeCondition is not null)
        {
            omissions.Add(TimeConditionCheckOmission);
        }

        omissions.AddRange(LeftOutSettings.Of(context, http));

        return omissions;
    }

    private static string? RefusalOf(ITransferContext context, HttpRequestOptions http, byte[]? body)
    {
        if (context.Upload is not null && UploadsPart(context))
        {
            return PartialUploadRefusal;
        }

        return body is null ? UnwrittenBodyRefusalOf(context, http) : ResumedBodyRefusalOf(context);
    }

    private static string? UnwrittenBodyRefusalOf(ITransferContext context, HttpRequestOptions http) =>
        http.Body is not null || context.Upload is not null ? UnwrittenBodyRefusal : null;

    private static string? ResumedBodyRefusalOf(ITransferContext context) =>
        context.Upload is null && context.ResumeFrom > 0 ? ResumedBodyRefusal : null;

    private static bool UploadsPart(ITransferContext context) =>
        context.ResumeFrom > 0 || context.ResumeUploadFromUnknownOffset || context.Range is not null || context.RangeText is not null;

    /// <summary>Gives the fields that go on the request itself.</summary>
    internal IEnumerable<KeyValuePair<string, string>> RequestHeaders => Headers.Where(header => !ContentFields.Contains(header.Key));

    /// <summary>Gives the fields that go on the content.</summary>
    internal IEnumerable<KeyValuePair<string, string>> ContentHeaders => Headers.Where(header => ContentFields.Contains(header.Key));

    /// <summary>Gives the body as text when it is UTF-8, else <see langword="null" />.</summary>
    internal string? BodyText
    {
        get
        {
            try
            {
                return Body is null ? null : new UTF8Encoding(false, true).GetString(Body);
            }
            catch (DecoderFallbackException)
            {
                return null;
            }
        }
    }

    /// <summary>The most a body read ahead may hold: a <c>-F</c> form or <c>-T</c> file larger than this is sent by curl but not written into the code, which then refuses to run.</summary>
    internal const long MaxReadAheadBytes = 1024 * 1024;

    private static byte[]? BodyOf(ITransferContext context, HttpRequestOptions http) =>
        http.Body switch
        {
            BytesBody bytes => bytes.Content.ToArray(),
            StreamBody stream => ReadAhead(stream.Content),
            _ => context.PostData?.ToArray() ?? (context.Upload is { } upload ? ReadAhead(upload) : null),
        };

    /// <summary>Reads a body held in a seekable stream of known, modest size (a <c>-F</c> form, a <c>-T</c> file) and puts the stream back where it was, so the transfer still sends it; any other stream gives <see langword="null" />.</summary>
    private static byte[]? ReadAhead(Stream stream)
    {
        if (!stream.CanSeek || !stream.CanRead || stream.Length > MaxReadAheadBytes)
        {
            return null;
        }

        var start = stream.Position;
        stream.Position = 0;
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        stream.Position = start;
        return bytes;
    }

    private static string DefaultMethod(ITransferContext context, HttpRequestOptions http)
    {
        if (http.Body is not null || context.PostData is not null || context.PostWithoutData)
        {
            return "POST";
        }

        return context.Upload is not null ? "PUT" : context.NoBody ? "HEAD" : "GET";
    }

    private static string UrlOf(CurlUrl url)
    {
        var host = url.IdnHost.Contains(':', StringComparison.Ordinal) && !url.IdnHost.StartsWith('[') ? "[" + url.IdnHost + "]" : url.IdnHost;
        var port = url.IsDefaultPort ? string.Empty : ":" + url.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var query = url.Query is null ? string.Empty : "?" + url.Query;
        return url.Scheme + "://" + host + port + url.RequestPath + query;
    }

    private static List<KeyValuePair<string, string>> HeadersOf(ITransferContext context, HttpRequestOptions http, byte[]? body)
    {
        List<KeyValuePair<string, string>> headers = [];
        AddUnlessGiven(headers, http.Headers, "User-Agent", http.UserAgent);
        AddUnlessGiven(headers, http.Headers, "Referer", http.Referer);
        AddUnlessGiven(headers, http.Headers, "Cookie", http.CookieStrings);
        AddUnlessGiven(headers, http.Headers, "Authorization", AuthenticationOf(context, http).Authorization);
        AddTimeCondition(headers, http.Headers, context.TimeCondition);
        AddUnlessGiven(headers, http.Headers, "Range", RangeOf(context, body));
        AddUnlessGiven(headers, http.Headers, "Content-Range", ContentRangeOf(context, http, body));
        AddUnlessGiven(headers, http.Headers, "Content-Type", http.Body?.ContentType ?? ContentTypeOfPostData(context));
        foreach (var line in http.Headers)
        {
            AddGiven(headers, line);
        }

        return headers;
    }

    /// <summary>The <c>Range</c> curl sends for a request without a body: a download's <c>-C</c> offset, else the <c>-r</c> text as typed.</summary>
    private static string? RangeOf(ITransferContext context, byte[]? body)
    {
        if (body is not null || context.Upload is not null)
        {
            return null;
        }

        if (context.ResumeFrom is > 0 and long offset)
        {
            return "bytes=" + offset.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-";
        }

        return context.RangeText is { } rangeText ? "bytes=" + rangeText : null;
    }

    /// <summary>The <c>Content-Range</c> curl sends for <c>-r</c> with a <c>-d</c> body; none for a <c>-F</c> form (a <see cref="StreamBody" />).</summary>
    private static string? ContentRangeOf(ITransferContext context, HttpRequestOptions http, byte[]? body) =>
        body is not null && context.Upload is null && http.Body is not StreamBody && context.RangeText is { } rangeText
            ? "bytes " + rangeText + "/" + body.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : null;

    private static string? ContentTypeOfPostData(ITransferContext context) =>
        context.PostData is null ? null : "application/x-www-form-urlencoded";

    /// <summary>
    /// The <c>Authorization</c> value curl sends before any challenge, or what is left out instead: Basic only when it is
    /// the one scheme allowed, Bearer only when no challenge scheme is allowed beside it, and nothing when curl signs.
    /// </summary>
    private static (string? Authorization, string? Omission) AuthenticationOf(ITransferContext context, HttpRequestOptions http)
    {
        if (http.AwsSigV4 is not null || http.HttpSignature is not null)
        {
            return (null, SignatureOmission);
        }

        return http.BearerToken is { } token ? BearerOf(token, http.AuthSchemes) : CredentialsOf(context.Credentials, http.AuthSchemes);
    }

    private static (string? Authorization, string? Omission) BearerOf(string token, HttpAuthSchemes schemes) =>
        schemes is HttpAuthSchemes.Bearer or HttpAuthSchemes.Basic ? ("Bearer " + token, null) : (null, ChallengeAuthenticationOmission);

    private static (string? Authorization, string? Omission) CredentialsOf(NetworkCredential? credentials, HttpAuthSchemes schemes) =>
        credentials is null ? (null, ChallengeWithoutCredentials(schemes)) : BasicOf(credentials, schemes);

    private static (string? Authorization, string? Omission) BasicOf(NetworkCredential credentials, HttpAuthSchemes schemes) =>
        schemes == HttpAuthSchemes.Basic
            ? ("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials.UserName + ":" + credentials.Password)), null)
            : (null, ChallengeAuthenticationOmission);

    private static string? ChallengeWithoutCredentials(HttpAuthSchemes schemes) =>
        schemes is HttpAuthSchemes.Digest or HttpAuthSchemes.Ntlm or HttpAuthSchemes.Negotiate ? ChallengeAuthenticationOmission : null;

    /// <summary>Adds <c>-z</c>'s field as curl sends it, the time in RFC 1123 form, unless <c>-H</c> names it.</summary>
    private static void AddTimeCondition(List<KeyValuePair<string, string>> headers, IReadOnlyList<string> given, TimeCondition? condition)
    {
        if (condition is null)
        {
            return;
        }

        var name = condition.Kind == TimeConditionKind.IfUnmodifiedSince ? "If-Unmodified-Since" : "If-Modified-Since";
        AddUnlessGiven(headers, given, name, condition.Value.UtcDateTime.ToString("r", System.Globalization.CultureInfo.InvariantCulture));
    }

    private static void AddUnlessGiven(List<KeyValuePair<string, string>> headers, IReadOnlyList<string> given, string name, string? value)
    {
        if (value is not null && !IsGiven(given, name))
        {
            headers.Add(new(name, value));
        }
    }

    private static bool IsGiven(IReadOnlyList<string> given, string name) =>
        given.Any(line => NameOf(line).Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Adds one <c>-H</c> line as curl sends it: <c>Name: value</c> sends the field, <c>Name;</c> sends it empty, and
    /// <c>Name:</c> only removes a field curl would add, which the generated code never adds, so it sends nothing.
    /// </summary>
    private static void AddGiven(List<KeyValuePair<string, string>> headers, string line)
    {
        var colon = line.IndexOf(':', StringComparison.Ordinal);
        if (colon > 0)
        {
            var value = line[(colon + 1)..].Trim();
            if (value.Length > 0)
            {
                headers.Add(new(line[..colon].Trim(), value));
            }

            return;
        }

        if (line.EndsWith(';'))
        {
            headers.Add(new(line[..^1].Trim(), string.Empty));
        }
    }

    private static string NameOf(string line)
    {
        var end = line.IndexOfAny([':', ';']);
        return end < 0 ? line.Trim() : line[..end].Trim();
    }
}
