using System.Text;
using Curl.Extension.Abstractions.Arguments;

namespace Curl.Extension.HttpFile;

/// <summary>
/// Reads the requests of a .http file (ADR-1073), as the Visual Studio and VS Code REST Client formats write them:
/// requests separated by lines starting with <c>###</c>; before a request line, blank lines, <c>#</c> and <c>//</c>
/// comments and <c>@name = value</c> file variables; the request line <c>[METHOD] URL [HTTP/version]</c>; <c>?</c> and
/// <c>&amp;</c> query lines right after it; header lines up to the first blank line; and the body up to the next
/// separator, its trailing blank lines dropped, or a single <c>&lt; path</c> line naming a file to send, or a single
/// <c>&lt;@ path</c> line naming a UTF-8 file to send with its variables substituted. In a body whose <c>Content-Type</c> is
/// <c>multipart/*</c>, every <c>&lt; path</c> and <c>&lt;@ path</c> line is replaced by its file (ADR-1883). A method is read in
/// any case (ADR-1776).
/// </summary>
internal sealed class HttpFileParser
{
    private const string Separator = "###";

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly HttpFileVariables variables;

    private readonly string lineEnding;

    private readonly Func<string, byte[]?>? readFile;

    private readonly List<HttpFileRequest> requests = [];

    private readonly List<string> headers = [];

    private readonly List<string> bodyLines = [];

    private string? method;

    private string url = string.Empty;

    private bool inBody;

    private bool isNamed;

    private int lineNumber;

    private int requestLineNumber;

    private string fileName = string.Empty;

    private HttpFileParser(HttpFileVariables variables, string lineEnding, Func<string, byte[]?>? readFile)
    {
        this.readFile = readFile;
        this.variables = variables;
        this.lineEnding = lineEnding;
    }

    /// <summary>Gives the requests in <paramref name="text" />, in file order, with their variables substituted.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="variables">The environment's variables; the file's own are added as they are read.</param>
    /// <param name="readFile">Gives the bytes of a file a <c>&lt;@</c> line, or a <c>&lt;</c> line of a multipart body, names, or <see langword="null" /> when it cannot be read; none can be read when this is <see langword="null" />.</param>
    /// <returns>The requests.</returns>
    /// <exception cref="ArgumentExpansionException">A header line has no colon, or a reference names no variable, or a <c>&lt;@</c> or multipart <c>&lt;</c> line cannot be sent (exit 2).</exception>
    /// <param name="fileName">The .http file's name, which a refusal gives with the line number.</param>
    public static IReadOnlyList<HttpFileRequest> Parse(string text, HttpFileVariables variables, Func<string, byte[]?>? readFile = null, string fileName = "")
    {
        HttpFileParser parser = new(variables, text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n", readFile) { fileName = fileName };
        foreach (string line in text.Split('\n'))
        {
            parser.lineNumber++;
            parser.Read(line.TrimEnd('\r'));
        }

        parser.FinishRequest();
        return parser.requests;
    }

    private static bool IsComment(string line) =>
        line.StartsWith('#') || line.StartsWith("//", StringComparison.Ordinal);

    private void Read(string line)
    {
        if (line.StartsWith(Separator, StringComparison.Ordinal))
        {
            FinishRequest();
        }
        else if (method is null)
        {
            ReadBeforeRequest(line.Trim());
        }
        else if (inBody)
        {
            bodyLines.Add(line);
        }
        else
        {
            ReadHeaderLine(line.Trim());
        }
    }

    private void ReadBeforeRequest(string line)
    {
        if (line.Length == 0 || IsComment(line))
        {
            return;
        }

        int equals = line.IndexOf('=', StringComparison.Ordinal);
        if (line.StartsWith('@') && equals > 0)
        {
            variables.Define(line[1..equals].Trim(), line[(equals + 1)..].Trim());
            return;
        }

        ReadRequestLine(line);
    }

    private string Location(int line) => $"{fileName} line {line}";

    /// <summary>Reads <c>[METHOD] URL [HTTP/version]</c>; a first word that is not a method is the URL of a GET.</summary>
    private void ReadRequestLine(string line)
    {
        (method, isNamed, string target) = HttpFileRequestLines.Split(line);
        requestLineNumber = lineNumber;
        url = variables.Substitute(target);
    }

    private void ReadHeaderLine(string line)
    {
        if (line.Length == 0)
        {
            inBody = true;
        }
        else if (headers.Count == 0 && (line.StartsWith('?') || line.StartsWith('&')))
        {
            url += variables.Substitute(line);
        }
        else if (!IsComment(line))
        {
            headers.Add(HttpFileRequestLines.Header(variables.Substitute(line), Location(lineNumber)));
        }
    }

    private void FinishRequest()
    {
        if (method is not null)
        {
            int count = bodyLines.Count;
            while (count > 0 && bodyLines[count - 1].Trim().Length == 0)
            {
                count--;
            }

            AddRequest(bodyLines.Take(count).ToList());
        }

        method = null;
        inBody = false;
        headers.Clear();
        bodyLines.Clear();
    }

    private byte[] ReadNamedFile(string path) =>
        readFile?.Invoke(path) ?? throw new ArgumentExpansionException($"http-file: cannot read '{path}'", CurlExitCode.FailedInit);

    private string TemplateBody(string line)
    {
        string path = variables.Substitute(line[3..].Trim());
        byte[] bytes = ReadNamedFile(path);
        try
        {
            return variables.Substitute(StrictUtf8.GetString(bytes).TrimStart('\uFEFF'));
        }
        catch (DecoderFallbackException)
        {
            throw new ArgumentExpansionException($"http-file: '{path}' is not UTF-8 text; use '< file' to send it as it is", CurlExitCode.FailedInit);
        }
    }

    private string? InlineBody(List<string> body)
    {
        if (body.Count == 0)
        {
            return null;
        }

        if (body.Count == 1 && body[0].StartsWith("<@ ", StringComparison.Ordinal))
        {
            return TemplateBody(body[0]);
        }

        return body.Find(line => line.StartsWith("<@", StringComparison.Ordinal)) is { } template
            ? throw new ArgumentExpansionException($"http-file: '{template}' is not supported; only '<@ file', alone in its body, is", CurlExitCode.FailedInit)
            : variables.Substitute(string.Join(lineEnding, body));
    }

    private bool DeclaresContentType(string prefix) =>
        HttpFileRequestLines.HeaderValue(headers, "Content-Type")?.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true;

    // REST Client writes a long form body as one pair a line, each after the first starting with '&'.
    private List<string> WithFormContinuationsJoined(List<string> body)
    {
        if (!DeclaresContentType("application/x-www-form-urlencoded"))
        {
            return body;
        }

        List<string> joined = [];
        foreach (string line in body)
        {
            if (joined.Count > 0 && line.TrimStart().StartsWith('&'))
            {
                joined[^1] += line.Trim();
            }
            else
            {
                joined.Add(line);
            }
        }

        return joined;
    }

    private string MultipartLine(string line)
    {
        if (line.StartsWith("<@ ", StringComparison.Ordinal))
        {
            return TemplateBody(line);
        }

        if (line.StartsWith("<@", StringComparison.Ordinal))
        {
            throw new ArgumentExpansionException($"http-file: '{line}' is not supported; only '<@ file' is", CurlExitCode.FailedInit);
        }

        // The escapes carry every byte of the file, UTF-8 or not, through the argument to curl's data.
        return line.StartsWith("< ", StringComparison.Ordinal)
            ? SurrogateEscapeUtf8.Decode(ReadNamedFile(variables.Substitute(line[2..].Trim())))
            : variables.Substitute(line);
    }

    private string? BodyText(List<string> body) =>
        body.Count > 0 && DeclaresContentType("multipart/") ? string.Join(lineEnding, body.Select(MultipartLine)) : InlineBody(WithFormContinuationsJoined(body));

    private void AddRequest(List<string> body)
    {
        string? bodyFile = body.Count == 1 && body[0].StartsWith("< ", StringComparison.Ordinal) ? variables.Substitute(body[0][2..].Trim()) : null;
        string? inline = bodyFile is not null ? null : BodyText(body);
        requests.Add(new HttpFileRequest(method!, HttpFileRequestLines.Url(url, isNamed, headers, Location(requestLineNumber)), [.. headers], inline, bodyFile));
    }
}
