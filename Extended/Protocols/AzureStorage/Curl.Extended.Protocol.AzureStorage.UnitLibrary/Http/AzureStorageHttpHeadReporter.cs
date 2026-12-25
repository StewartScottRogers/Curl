using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.AzureStorage.Http;

/// <summary>
/// Shows each request head and response head line as curl does for http (ADR-1244): the request head goes to
/// <see cref="ITransferEvents.ReportRequestHeader"/>, so <c>-v</c> prints it as <c>&gt;</c> lines, and each response line,
/// the status line and the final empty line included, goes to <see cref="ITransferEvents.ReportResponseHeader"/>, so
/// <c>-v</c> prints it as a <c>&lt;</c> line, and to the header output of <c>-i</c> and <c>-D</c>. It also remembers the
/// last response's status, version, header fields and content type and the heads' size for <c>-w</c> (ADR-1260), and for
/// <c>--retry</c>, which reads the status and <c>Retry-After</c> (EXT-285).
/// </summary>
/// <param name="events">Where the heads are reported for <c>-v</c> and <c>--trace</c>.</param>
/// <param name="headerOutput">The <c>-i</c> or <c>-D</c> stream, or <see langword="null"/> for neither.</param>
public sealed class AzureStorageHttpHeadReporter(ITransferEvents events, Stream? headerOutput)
{
    private const string ContentTypePrefix = "Content-Type:";

    private int responseCode;
    private Version? httpVersion;
    private string? contentType;
    private long headerSize;
    private string? serverHost;
    private int serverPort;
    private List<KeyValuePair<string, string>> headers = [];

    /// <summary>Gets a reporter that shows nothing.</summary>
    public static AzureStorageHttpHeadReporter None => new(NoTransferEvents.Instance, null);

    /// <summary>
    /// Gets what <c>-w</c> reports about the exchange so far: the last response's status code, HTTP version and
    /// <c>Content-Type</c>, its header fields, and the size of every response head read; <see langword="null"/> before any response head.
    /// </summary>
    public TransferReport? Report => ReportWith(0);

    /// <summary>Gets what <see cref="Report"/> gets, with the body bytes received added for <c>%{size_download}</c>; <see langword="null"/> before any response head.</summary>
    /// <param name="downloadSize">The body bytes received.</param>
    /// <returns>The report, or <see langword="null"/>.</returns>
    public TransferReport? ReportWith(long downloadSize) => httpVersion is null
        ? null
        : new TransferReport { AnsweredOverHttp = true, ResponseCode = responseCode, HttpVersion = httpVersion, ContentType = contentType, HeaderSize = headerSize, ResponseHeaders = headers.ToArray(), DownloadSize = downloadSize, ServerHost = serverHost, ServerPort = serverPort };

    /// <summary>Gets the time <c>-R</c> gives the downloaded file: the last response's <c>Last-Modified</c>, read as curl reads a date; <see langword="null"/> when it has none or it is the instant before the epoch, which curl takes as no time.</summary>
    public long? LastModifiedUnixSeconds
    {
        get
        {
            string? value = headers.LastOrDefault(header => header.Key.Equals("Last-Modified", StringComparison.OrdinalIgnoreCase)).Value;
            long? seconds = value is null ? null : CurlDateParser.ParseOrEpoch(value);
            return seconds == -1 ? null : seconds;
        }
    }

    /// <summary>Remembers the server the requests go to, which <see cref="ReportWith"/> puts in the report as <see cref="TransferReport.ServerHost"/> and <see cref="TransferReport.ServerPort"/>.</summary>
    /// <param name="host">The endpoint's host.</param>
    /// <param name="port">The endpoint's port.</param>
    public void ReportServer(string host, int port)
    {
        serverHost = host;
        serverPort = port;
    }

    /// <summary>Reports a request head exactly as written, its CRLFs and final empty line included.</summary>
    /// <param name="head">The head's bytes.</param>
    public void ReportRequestHead(ReadOnlySpan<byte> head)
    {
        events.ReportRequestHeader(head);
    }

    /// <summary>Reports one response head line, read without its line ending, with CRLF after it.</summary>
    /// <param name="line">The line.</param>
    /// <param name="cancellationToken">Cancels the write to the header output.</param>
    /// <returns>A task that completes when the line is written.</returns>
    public async ValueTask ReportResponseLineAsync(string line, CancellationToken cancellationToken)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(line + "\r\n");
        Remember(line, bytes.Length);
        events.ReportResponseHeader(bytes);
        if (headerOutput is not null)
        {
            await headerOutput.WriteAsync(bytes, cancellationToken);
        }
    }

    private void Remember(string line, int length)
    {
        headerSize += length;
        if (line.StartsWith("HTTP/", StringComparison.Ordinal))
        {
            string[] parts = line.Split(' ', 3);
            httpVersion = parts[0] == "HTTP/1.0" ? new Version(1, 0) : new Version(1, 1);
            responseCode = parts.Length > 1 && int.TryParse(parts[1], out int code) ? code : 0;
            contentType = null;
            headers = [];
        }
        else
        {
            RememberHeaderField(line);
        }
    }

    private void RememberHeaderField(string line)
    {
        if (line.IndexOf(':', StringComparison.Ordinal) is > 0 and int colon)
        {
            headers.Add(new(line[..colon], line[(colon + 1)..].Trim()));
            if (line.StartsWith(ContentTypePrefix, StringComparison.OrdinalIgnoreCase))
            {
                contentType = line[ContentTypePrefix.Length..].Trim();
            }
        }
    }
}
