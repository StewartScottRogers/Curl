using System.Text;

namespace Curl.Extension.CodeGeneration;

/// <summary>
/// One HTTP request as the generated code sends it (ADR-1138): the method and URL curl sends, the request fields the
/// command line gave (with <c>-A</c>, <c>-e</c>, <c>-b</c> strings, the body's <c>Content-Type</c> and the credentials' <c>Authorization</c>
/// among them), the body, and whether redirects are followed and the body decompressed.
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

    /// <summary>What a command line with <c>-b</c> cookie files leaves out.</summary>
    internal const string CookieFilesOmission = "the cookies curl reads from -b files are not sent by this code.";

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
            HeadersOf(context, http),
            body,
            http.FollowRedirects,
            http.MaxRedirects,
            http.Compressed)
        {
            Refusal = RefusalOf(context, http, body),
            Omissions = http.HasCookieFiles ? [CookieFilesOmission] : [],
        };
    }

    private static string? RefusalOf(ITransferContext context, HttpRequestOptions http, byte[]? body)
    {
        if (context.Upload is not null && UploadsPart(context))
        {
            return PartialUploadRefusal;
        }

        return body is null && (http.Body is not null || context.Upload is not null) ? UnwrittenBodyRefusal : null;
    }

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

    private static List<KeyValuePair<string, string>> HeadersOf(ITransferContext context, HttpRequestOptions http)
    {
        List<KeyValuePair<string, string>> headers = [];
        AddUnlessGiven(headers, http.Headers, "User-Agent", http.UserAgent);
        AddUnlessGiven(headers, http.Headers, "Referer", http.Referer);
        AddUnlessGiven(headers, http.Headers, "Cookie", http.CookieStrings);
        AddUnlessGiven(headers, http.Headers, "Authorization", AuthorizationOf(context, http));
        AddUnlessGiven(headers, http.Headers, "Content-Type", http.Body?.ContentType ?? ContentTypeOfPostData(context));
        foreach (var line in http.Headers)
        {
            AddGiven(headers, line);
        }

        return headers;
    }

    private static string? ContentTypeOfPostData(ITransferContext context) =>
        context.PostData is null ? null : "application/x-www-form-urlencoded";

    private static string? AuthorizationOf(ITransferContext context, HttpRequestOptions http)
    {
        if (http.BearerToken is not null)
        {
            return "Bearer " + http.BearerToken;
        }

        var credentials = context.Credentials;
        return credentials is null ? null : "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials.UserName + ":" + credentials.Password));
    }

    private static void AddUnlessGiven(List<KeyValuePair<string, string>> headers, IReadOnlyList<string> given, string name, string? value)
    {
        if (value is not null && !given.Any(line => NameOf(line).Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            headers.Add(new(name, value));
        }
    }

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
