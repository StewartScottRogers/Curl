using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Collects the heads of one exchange line by line: folds continuation lines into the
/// header before them, splits each header at its colon, and holds the combined size of
/// every head, 1xx heads included, to curl's limit.
/// </summary>
internal sealed class HttpResponseHeadBuilder
{
    /// <summary>
    /// The combined head size curl 8.21.0 allows: heads totalling 307200 bytes are accepted
    /// and one more byte fails with exit 56 (measured, BL-169).
    /// </summary>
    internal const int MaximumHeadSize = 307200;

    private readonly StringBuilder headText = new();

    private readonly List<HttpResponseHeader> headers = [];

    private readonly StringBuilder pendingHeader = new();

    private bool hasPendingHeader;

    private string pendingTerminator = string.Empty;

    private string? location;

    private int headStatusCode;

    /// <summary>
    /// Gets the header added last to the current head, its continuation lines folded in; valid
    /// once <see cref="AddLine" />, <see cref="EndHead" /> or <see cref="EndHeadAtClose" /> has
    /// completed a header of it.
    /// </summary>
    internal HttpResponseHeader LastHeader => headers[^1];

    /// <summary>Gets the last <c>Content-Type</c> value of the current head, or <see langword="null" /> when it has none.</summary>
    internal string? ContentType => headers.LastOrDefault(header => string.Equals(header.Name, "Content-Type", StringComparison.OrdinalIgnoreCase))?.Value;

    /// <summary>
    /// Gets the header the current head's last header line started, its continuation lines so
    /// far folded in, as it would be added were it whole now; valid once <see cref="AddLine" />
    /// has started a header that no later line has completed.
    /// </summary>
    internal HttpResponseHeader PendingHeader => ToHeader(pendingHeader.ToString());

    /// <summary>
    /// Gets how many headers of the current head have been read, counting a pending one: libcurl stores a header line as it reads it.
    /// </summary>
    internal int HeaderCountWithPending => headers.Count + (hasPendingHeader ? 1 : 0);

    /// <summary>Gets the head's headers, one still awaiting a continuation included.</summary>
    internal IReadOnlyList<HttpResponseHeader> HeadersWithPending => hasPendingHeader ? [.. headers, PendingHeader] : [.. headers];

    /// <summary>Gets the current head's headers, one still awaiting a continuation left out.</summary>
    internal IReadOnlyList<HttpResponseHeader> WholeHeaders => [.. headers];

    /// <summary>Gets the status code of the last status line, 0 before the first.</summary>
    internal int StatusCode => headStatusCode;

    /// <summary>
    /// Starts the next response's head with its status line, dropping the previous head's
    /// headers but keeping its bytes.
    /// </summary>
    /// <param name="statusLine">The status line.</param>
    /// <param name="statusCode">The status code the status line carries.</param>
    /// <exception cref="HttpTransferException">
    /// The status line holds a NUL byte (exit 8, <c>NUL byte in header</c>), which curl 8.22.0
    /// refuses before writing it, as it refuses one in a header line (CGR-116, BL-3645); or the
    /// heads grew past <see cref="MaximumHeadSize" /> (exit 56).
    /// </exception>
    internal void StartHead(HttpLine statusLine, int statusCode)
    {
        RefuseNulByte(statusLine);
        headStatusCode = statusCode;
        headers.Clear();
        Append(statusLine.Content, statusLine.Terminator);
    }

    /// <summary>
    /// Adds one header line, or folds a continuation line into the header before it: that
    /// header loses its trailing blanks and gains one space and the continuation without its
    /// leading blanks. The folded line is held to the same
    /// <see cref="HttpLineReader.MaximumLineLength" /> as a single line, as curl 8.21.0 holds it.
    /// </summary>
    /// <param name="line">A non-empty line after the status line.</param>
    /// <exception cref="HttpTransferException">
    /// The line holds a NUL byte (exit 8, <c>NUL byte in header</c>); or has no colon (exit 8,
    /// <c>Header without colon</c>); or is a
    /// second <c>Location</c> header that differs from the first (exit 8,
    /// <c>Multiple Location headers</c>); or the heads grew past <see cref="MaximumHeadSize" />
    /// (exit 56); or a folded line reached <see cref="HttpLineReader.MaximumLineLength" /> (exit 100).
    /// </exception>
    internal void AddLine(HttpLine line)
    {
        RefuseNulByte(line);
        if (FoldsIntoPendingHeader(line))
        {
            Fold(line);
            return;
        }

        CommitPendingHeader();
        string content = line.Content;
        if (!content.Contains(':', StringComparison.Ordinal))
        {
            throw HeaderWithoutColon();
        }

        KeepLocation(ToHeader(content));
        HoldAsPending(line);
    }

    /// <summary>
    /// Tells whether <see cref="AddLine" /> or <see cref="HttpLine.RefuseCarriageReturn" /> would refuse the line, a
    /// colon apart: it holds a CR or a NUL, or it is a second, different <c>Location</c>.
    /// </summary>
    internal bool Refuses(HttpLine line) =>
        line.Content.AsSpan().ContainsAny('\r', '\0') || (!FoldsIntoPendingHeader(line) && ContradictsLocation(line.Content));

    /// <summary>
    /// Adds, unrefused, the last header line of a head cut off before the next byte, which is when curl judges a line
    /// (measured, BL-7404). The line has a colon, or continues a header.
    /// </summary>
    internal void AddCutLine(HttpLine line)
    {
        if (FoldsIntoPendingHeader(line))
        {
            Fold(line);
            return;
        }

        CommitPendingHeader();
        HoldAsPending(line);
    }

    private void HoldAsPending(HttpLine line)
    {
        pendingHeader.Clear().Append(line.Content);
        pendingTerminator = line.Terminator;
        hasPendingHeader = true;
    }

    // The pending header is not committed yet, so its Location counts beside the committed one.
    private bool ContradictsLocation(string content)
    {
        int colon = content.IndexOf(':', StringComparison.Ordinal);
        if (headStatusCode < 200 || colon < 0 || !content.AsSpan(0, colon).Trim(" \t").Equals("Location", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string value = content[(colon + 1)..].Trim(' ', '\t');
        return value.Length > 0 && location is not null && !location.Equals(value, StringComparison.Ordinal);
    }

    /// <summary>Drops the header still waiting for a line that may fold into it, so it is not part of the head.</summary>
    internal void DropPendingHeader() => hasPendingHeader = false;

    /// <summary>
    /// Ends the current head at its empty line.
    /// </summary>
    /// <param name="emptyLine">The empty line.</param>
    /// <exception cref="HttpTransferException">The heads grew past <see cref="MaximumHeadSize" /> (exit 56).</exception>
    internal void EndHead(HttpLine emptyLine)
    {
        CommitPendingHeader();
        Append(string.Empty, emptyLine.Terminator);
    }

    /// <summary>
    /// Ends the current head where the peer closed, keeping the headers already received and
    /// the unfinished line the peer sent last when it is a lone carriage return, which curl
    /// 8.22.0 writes with the head (measured, BL-3556 Notes).
    /// </summary>
    /// <param name="unfinishedLine">The bytes after the last whole line.</param>
    /// <exception cref="HttpTransferException">The heads grew past <see cref="MaximumHeadSize" /> (exit 56).</exception>
    internal void EndHeadAtClose(ReadOnlySpan<byte> unfinishedLine)
    {
        CommitPendingHeader();
        if (unfinishedLine is [(byte)'\r'])
        {
            Append(string.Empty, "\r");
        }
    }

    /// <summary>
    /// Builds the final head.
    /// </summary>
    /// <param name="statusLine">The final response's status line.</param>
    /// <param name="bodyPrefix">The bytes read past the head.</param>
    /// <returns>The head.</returns>
    internal HttpResponseHead Build(HttpStatusLine statusLine, byte[] bodyPrefix) =>
        new(statusLine, [.. headers], HeadBytesSoFar(), bodyPrefix);

    /// <summary>Gives the bytes of every head line accepted so far, 1xx heads included.</summary>
    /// <returns>The head lines' bytes, in Latin-1.</returns>
    internal byte[] HeadBytesSoFar() => Encoding.Latin1.GetBytes(headText.ToString());

    /// <summary>Gets how many bytes <see cref="HeadBytesSoFar" /> gives.</summary>
    internal int HeadLengthSoFar => headText.Length;

    /// <summary>Gives the head bytes from <paramref name="start" /> up to <paramref name="end" /> of <see cref="HeadBytesSoFar" />.</summary>
    internal byte[] HeadBytesBetween(int start, int end) => Encoding.Latin1.GetBytes(headText.ToString(start, end - start));

    /// <summary>Gives how many whole headers of the current head begin before <paramref name="length" /> bytes of the heads.</summary>
    internal int HeadersBefore(int length) => headers.Count(header => header.LineStart < length);

    /// <summary>
    /// Gives the bytes of every head line received so far: <see cref="HeadBytesSoFar" /> and the
    /// pending header, whole as a line though held in case the next line folds into it, which
    /// curl 8.22.0 writes as soon as its line ends (upstream test415, BL-2867).
    /// </summary>
    /// <returns>The head lines' bytes, in Latin-1.</returns>
    internal byte[] HeadBytesWithPendingHeader() =>
        Encoding.Latin1.GetBytes(hasPendingHeader ? $"{headText}{pendingHeader}{pendingTerminator}" : headText.ToString());

    /// <summary>
    /// Determines whether a header line folds into the header before it: it is a continuation
    /// line and a header of the current head is pending. A continuation line with no header
    /// before it is a header of its own, as curl 8.21.0's <c>Curl_headers_push</c> takes it
    /// rather than failing (measured, upstream test1473, BL-1805): its name loses the leading
    /// blanks, but the line is written as received (CGR-118, BL-3647).
    /// </summary>
    /// <param name="line">A non-empty line after the status line.</param>
    /// <returns><see langword="true" /> when the line folds into the pending header.</returns>
    internal bool FoldsIntoPendingHeader(HttpLine line) => line.IsContinuation && hasPendingHeader;

    private void Fold(HttpLine line)
    {
        while (HttpLine.IsBlank(pendingHeader[^1]))
        {
            pendingHeader.Length--;
        }

        pendingHeader.Append(' ').Append(line.Content.AsSpan().TrimStart(" \t"));
        pendingTerminator = line.Terminator;
        if (pendingHeader.Length + pendingTerminator.Length >= HttpLineReader.MaximumLineLength)
        {
            throw new HttpTransferException(CurlExitCode.TooLarge, HttpTransferMessages.LineTooLarge);
        }
    }

    /// <summary>
    /// Keeps the first non-empty <c>Location</c> value of the exchange and refuses a later one
    /// that differs from it, as curl 8.21.0's <c>http_header_l</c> does for every status code;
    /// an empty value, or an exact repeat, is ignored, and so is any value in a 1xx head, as 8.24.0
    /// reads <c>Location</c> only from status 200 up (upstream test1816, BL-6839). The refusal carries the head bytes
    /// accepted before the refused line, which libcurl 8.22.0 has already written (test580).
    /// </summary>
    private void KeepLocation(HttpResponseHeader header)
    {
        if (!header.Name.Equals("Location", StringComparison.OrdinalIgnoreCase) || header.Value.Length == 0 || headStatusCode < 200)
        {
            return;
        }

        if (location is not null && !location.Equals(header.Value, StringComparison.Ordinal))
        {
            throw new HttpTransferException(CurlExitCode.WeirdServerReply, HttpTransferMessages.MultipleLocationHeaders)
            {
                InfoLines = [HttpTransferMessages.MultipleLocationHeaders],
                HeadBytesBeforeFailure = HeadBytesSoFar(),
            };
        }

        location = header.Value;
    }

    private void CommitPendingHeader()
    {
        if (!hasPendingHeader)
        {
            return;
        }

        string header = pendingHeader.ToString();
        headers.Add(ToHeader(header));
        hasPendingHeader = false;
        Append(header, pendingTerminator);
    }

    private HttpResponseHeader ToHeader(string header)
    {
        int colon = header.IndexOf(':', StringComparison.Ordinal);
        return new HttpResponseHeader(header[..colon].TrimStart(' ', '\t'), header[(colon + 1)..].Trim(' ', '\t')) { LineStart = headText.Length };
    }

    private void Append(string content, string terminator)
    {
        headText.Append(content).Append(terminator);
        if (headText.Length > MaximumHeadSize)
        {
            throw HttpTransferException.Failf(CurlExitCode.RecvError, HttpTransferMessages.HeadTooLarge(headText.Length));
        }
    }

    private static void RefuseNulByte(HttpLine line)
    {
        if (line.Content.Contains('\0', StringComparison.Ordinal))
        {
            throw HttpTransferException.Failf(CurlExitCode.WeirdServerReply, HttpTransferMessages.NulByteInHeader);
        }
    }

    private static HttpTransferException HeaderWithoutColon() =>
        HttpTransferException.Failf(CurlExitCode.WeirdServerReply, HttpTransferMessages.HeaderWithoutColon);
}
