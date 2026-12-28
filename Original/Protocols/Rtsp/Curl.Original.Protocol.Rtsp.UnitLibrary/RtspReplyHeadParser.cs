using System.Globalization;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Reads the lines of an RTSP reply head one at a time, as curl 8.21.0 reads them: the status
/// line first, then header lines up to the blank line, taking the status code, <c>CSeq</c> and
/// <c>Content-Length</c> (ADR-0169).
/// </summary>
/// <remarks>
/// Measured (BL-591): a status line must be <c>RTSP/1.0</c>, one blank and a number of at most
/// 999, or the transfer fails with 8, <c>Weird server reply</c> (<c>RTSP/1.0 abc</c>,
/// <c>RTSP/2.0 200 OK</c>). <c>CSeq:</c> is matched in any case and read as C's
/// <c>sscanf(": %ld")</c> reads it, so <c>cseq:   1 </c> and <c>CSeq: 1x</c> are both 1 and a
/// later <c>CSeq</c> replaces an earlier one; a value with no number fails with 85,
/// <c>Unable to read the CSeq header: [&lt;line&gt;]</c>. A <c>Content-Length</c> is a comma list
/// of equal decimal numbers (<c>2, 2</c>), and a second one must agree with the first; anything
/// else fails with 8, <c>Invalid Content-Length: value</c>, while a number too large for 64 bits
/// is accepted and leaves no body (BL-840), its line reported after <c>Overflow Content-Length: value</c>
/// and the connection closed after the transfer (BL-1403), as it is after a <c>Connection</c> header naming <c>close</c>
/// (STD-542), unless a <c>--max-filesize</c> limit is set, when it fails
/// with 63, <c>Maximum file size exceeded</c> (BL-1292). A carriage return inside a line fails with 8,
/// <c>Carriage return found in header</c> (on the status line only once it has passed the
/// status check), a NUL byte anywhere in a line, checked before the carriage return and colon
/// and on the status line too once it has passed the status check, with 8, <c>NUL byte in header</c>
/// (BL-1406), a second <c>Location</c> whose value differs from the first with 8,
/// <c>Multiple Location headers</c> (BL-1406), and a header line with no colon with 8, <c>Header without colon</c>; each
/// header line arrives with its continuation lines already joined (<see cref="RtspHeaderFolding" />).
/// The line that fails is not written. A <c>Session</c> header, in any case, is handed to <c>session</c>, which keeps
/// the first ID and fails a different one with 86 as the line is read (BL-592).
/// </remarks>
/// <param name="session">The transfer's session state, which reads each <c>Session</c> header.</param>
/// <param name="maxFileSize">
/// The transfer's <c>--max-filesize</c> limit; when it is above 0, a <c>Content-Length</c> number
/// too large for 64 bits fails with 63 as its line is read, the line not written (BL-1292).
/// </param>
internal sealed class RtspReplyHeadParser(RtspSessionState session, long? maxFileSize = null)
{
    /// <summary>The exit 8 message for a status line curl does not accept.</summary>
    internal const string WeirdServerReply = "Weird server reply";

    /// <summary>The exit 8 message for a <c>Content-Length</c> that is not a number.</summary>
    internal const string InvalidContentLength = "Invalid Content-Length: value";

    /// <summary>The exit 63 message for a <c>Content-Length</c> over the <c>--max-filesize</c> limit.</summary>
    internal const string MaxFileSizeExceeded = "Maximum file size exceeded";

    /// <summary>The <c>-v</c> line for a <c>Content-Length</c> number too large for 64 bits.</summary>
    internal const string OverflowContentLength = "Overflow Content-Length: value";

    /// <summary>The exit 8 message for a carriage return inside a line of the head.</summary>
    internal const string CarriageReturnInHeader = "Carriage return found in header";

    /// <summary>The exit 8 message for a header line with no colon.</summary>
    internal const string HeaderWithoutColon = "Header without colon";

    /// <summary>The exit 8 message for a NUL byte in a line of the head.</summary>
    internal const string NulByteInHeader = "NUL byte in header";

    /// <summary>The exit 8 message for a second <c>Location</c> header that differs from the first.</summary>
    internal const string MultipleLocationHeaders = "Multiple Location headers";

    private const string Version = "RTSP/1.0";

    private const int MaximumStatusCode = 999;

    private const string WhiteSpace = " \t\r\n\v\f";

    private long? declaredLength;

    private bool lengthTooLarge;

    private string? location;

    private readonly List<string> challenges = [];

    /// <summary>
    /// Gets the value of every <c>WWW-Authenticate</c> header read so far, in order, for a <c>401</c>
    /// to be answered with credentials (BL-2818).
    /// </summary>
    internal IReadOnlyList<string> Challenges => challenges;

    private readonly List<KeyValuePair<string, string>> headerLines = [];

    /// <summary>Gets every header line read so far, name and value, in order, for <c>%{num_headers}</c> (BL-3960).</summary>
    internal IReadOnlyList<KeyValuePair<string, string>> HeaderLines => headerLines;

    /// <summary>Gets a value indicating whether the status line has been read.</summary>
    internal bool HasStatus { get; private set; }

    /// <summary>Gets a value indicating whether the blank line that ends the head has been read.</summary>
    internal bool IsComplete { get; private set; }

    /// <summary>Gets the status code, or 0 before the status line has been read.</summary>
    internal int StatusCode { get; private set; }

    /// <summary>Gets the reply's <c>CSeq</c>, or 0 when none has been read.</summary>
    internal long SequenceNumber { get; private set; }

    /// <summary>
    /// Gets the reply's <c>Content-Length</c>, or 0 when none has been read or its number is too
    /// large for 64 bits.
    /// </summary>
    internal long ContentLength => declaredLength ?? 0;

    /// <summary>
    /// Gets a value indicating whether the line just read is a <c>Content-Length</c> whose number
    /// is too large for 64 bits, for which curl 8.21.0 reports <see cref="OverflowContentLength" />
    /// before the line itself (measured, BL-1403).
    /// </summary>
    internal bool LineOverflowedContentLength { get; private set; }

    /// <summary>Gets a value indicating whether a <c>Transfer-Encoding</c> line has named <c>chunked</c>.</summary>
    internal bool IsChunked { get; private set; }

    /// <summary>Reads one line of the head.</summary>
    /// <param name="line">The line, with its line ending.</param>
    /// <exception cref="RtspTransferException">curl refuses the line.</exception>
    internal void Accept(ReadOnlySpan<byte> line)
    {
        string text = Encoding.Latin1.GetString(line);
        LineOverflowedContentLength = false;
        if (!HasStatus)
        {
            StatusCode = ParseStatusCode(text);
            RefuseNulByte(text);
            RefuseCarriageReturn(text);
            HasStatus = true;
        }
        else if (text is "\n" or "\r\n")
        {
            IsComplete = true;
        }
        else
        {
            RefuseNulByte(text);
            RefuseCarriageReturn(text);
            RefuseMissingColon(text);
            AcceptHeader(text);
            int colon = text.IndexOf(':', StringComparison.Ordinal);
            headerLines.Add(new(text[..colon], text.AsSpan(colon + 1).Trim(WhiteSpace).ToString()));
        }
    }

    /// <summary>Fails with 8 when a NUL byte comes anywhere in the line.</summary>
    private static void RefuseNulByte(string line)
    {
        if (line.Contains('\0'))
        {
            throw new RtspTransferException(CurlExitCode.WeirdServerReply, NulByteInHeader);
        }
    }

    /// <summary>Fails with 8 when a carriage return comes anywhere but just before the line feed.</summary>
    private static void RefuseCarriageReturn(string line)
    {
        ReadOnlySpan<char> content = line.AsSpan(0, line.Length - 1);
        if (content[..^(content.EndsWith('\r') ? 1 : 0)].Contains('\r'))
        {
            throw new RtspTransferException(CurlExitCode.WeirdServerReply, CarriageReturnInHeader);
        }
    }

    private static void RefuseMissingColon(string line)
    {
        if (!line.Contains(':', StringComparison.Ordinal))
        {
            throw new RtspTransferException(CurlExitCode.WeirdServerReply, HeaderWithoutColon);
        }
    }

    /// <summary>
    /// Reads the status code from a status line: the text up to the first blank, trimmed, is
    /// <c>RTSP/1.0</c>, and the digits right after that blank are a number of at most 999.
    /// </summary>
    /// <param name="line">The status line, with its line ending.</param>
    private static int ParseStatusCode(string line)
    {
        int blank = line.IndexOf(' ', StringComparison.Ordinal);
        if (blank < 0 || !line.AsSpan(0, blank).Trim(" \t").SequenceEqual(Version))
        {
            throw Weird();
        }

        ReadOnlySpan<char> rest = line.AsSpan(blank + 1);
        ReadOnlySpan<char> number = rest[..rest.IndexOfAnyExceptInRange('0', '9')];
        return int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int code) && code <= MaximumStatusCode
            ? code
            : throw Weird();
    }

    private static RtspTransferException Weird() => new(CurlExitCode.WeirdServerReply, WeirdServerReply);

    private void AcceptHeader(string line)
    {
        if (line.StartsWith("CSeq:", StringComparison.OrdinalIgnoreCase))
        {
            SequenceNumber = ParseSequenceNumber(line);
        }
        else if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
        {
            AcceptContentLength(line["Content-Length:".Length..]);
        }
        else if (line.StartsWith("Transfer-Encoding:", StringComparison.OrdinalIgnoreCase))
        {
            IsChunked |= line["Transfer-Encoding:".Length..].Contains("chunked", StringComparison.OrdinalIgnoreCase);
        }
        else if (line.StartsWith("Connection:", StringComparison.OrdinalIgnoreCase))
        {
            CloseConnectionWhenNamed(line["Connection:".Length..]);
        }
        else if (line.StartsWith("Location:", StringComparison.OrdinalIgnoreCase))
        {
            KeepLocation(line.AsSpan("Location:".Length).Trim(WhiteSpace).ToString());
        }
        else
        {
            AcceptSessionOrAuthenticationHeader(line);
        }
    }

    /// <summary>Closes the connection after the transfer when a <c>Connection</c> value names <c>close</c> among its comma-separated options.</summary>
    private void CloseConnectionWhenNamed(string value)
    {
        foreach (string option in value.Split(','))
        {
            if (option.AsSpan().Trim(WhiteSpace).Equals("close", StringComparison.OrdinalIgnoreCase))
            {
                session.CloseConnection();
            }
        }
    }

    /// <summary>Reads a <c>Session</c>, <c>Transport</c> or <c>WWW-Authenticate</c> header; ignores any other.</summary>
    private void AcceptSessionOrAuthenticationHeader(string line)
    {
        if (line.StartsWith("Session:", StringComparison.OrdinalIgnoreCase))
        {
            session.AcceptSession(line["Session:".Length..]);
        }
        else if (line.StartsWith("Transport:", StringComparison.OrdinalIgnoreCase))
        {
            session.AcceptTransport(line["Transport:".Length..]);
        }
        else if (line.StartsWith("WWW-Authenticate:", StringComparison.OrdinalIgnoreCase))
        {
            challenges.Add(line.AsSpan("WWW-Authenticate:".Length).Trim(WhiteSpace).ToString());
        }
    }

    /// <summary>Reads a <c>CSeq</c> value as <c>sscanf(": %ld")</c> does: blanks, a sign, digits.</summary>
    private static long ParseSequenceNumber(string line)
    {
        ReadOnlySpan<char> value = line.AsSpan("CSeq:".Length).TrimStart(WhiteSpace);
        int signLength = value.StartsWith('-') || value.StartsWith('+') ? 1 : 0;
        int end = value[signLength..].IndexOfAnyExceptInRange('0', '9');
        ReadOnlySpan<char> number = end < 0 ? value : value[..(signLength + end)];
        return long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long sequenceNumber)
            ? sequenceNumber
            : throw new RtspTransferException(CurlExitCode.RtspCseqError, $"Unable to read the CSeq header: [{line}]");
    }

    /// <summary>
    /// Reads a <c>Content-Length</c> value as a comma list of decimal numbers, each with blanks
    /// around it, that must all equal every number read before; a number too large for 64 bits
    /// leaves the length unknown, which ends every check (measured, BL-840).
    /// </summary>
    private void AcceptContentLength(string value)
    {
        foreach (string item in value.AsSpan().Trim(WhiteSpace).ToString().Split(','))
        {
            if (lengthTooLarge)
            {
                return;
            }

            AcceptContentLengthItem(item.AsSpan().Trim(" \t").ToString());
        }
    }

    private void AcceptContentLengthItem(string item)
    {
        if (item.Length == 0 || item.AsSpan().ContainsAnyExceptInRange('0', '9'))
        {
            throw InvalidLength();
        }

        lengthTooLarge = !long.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out long length);
        RefuseTooLargeLengthUnderLimit();
        LineOverflowedContentLength = lengthTooLarge;
        CloseConnectionOnOverflow();
        declaredLength = lengthTooLarge || declaredLength is null || declaredLength == length ? length : throw InvalidLength();
    }

    /// <summary>
    /// Fails with 63 when the number just read is too large for 64 bits and a
    /// <c>--max-filesize</c> limit above 0 is set, as curl 8.21.0 does (measured, BL-1292).
    /// </summary>
    private void RefuseTooLargeLengthUnderLimit()
    {
        if (lengthTooLarge && maxFileSize > 0)
        {
            throw new RtspTransferException(CurlExitCode.FilesizeExceeded, MaxFileSizeExceeded);
        }
    }

    private void CloseConnectionOnOverflow()
    {
        if (lengthTooLarge)
        {
            session.CloseConnection();
        }
    }

    /// <summary>
    /// Keeps the first non-empty <c>Location</c> value and refuses a later one that differs from
    /// it, as curl 8.21.0's shared <c>http_header_l</c> does; an empty value, or a repeat that
    /// differs only in surrounding blanks, is ignored (measured, BL-1406).
    /// </summary>
    private void KeepLocation(string value)
    {
        if (value.Length == 0)
        {
            return;
        }

        if (location is not null && !location.Equals(value, StringComparison.Ordinal))
        {
            throw new RtspTransferException(CurlExitCode.WeirdServerReply, MultipleLocationHeaders);
        }

        location = value;
    }

    private static RtspTransferException InvalidLength() => new(CurlExitCode.WeirdServerReply, InvalidContentLength);
}
