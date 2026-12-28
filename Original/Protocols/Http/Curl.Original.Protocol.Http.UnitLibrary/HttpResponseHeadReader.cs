using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Reads the head of an HTTP/1.0 or HTTP/1.1 response from an <see cref="IConnection" />:
/// the status line and headers, reading past any 1xx informational responses to the final
/// one, and failing with the exit code and message curl 8.21.0 reports.
/// </summary>
/// <remarks>
/// Lines may end in a carriage return and line feed or in a line feed alone, and a line that
/// starts with a blank continues the header before it. A peer that closes before a final
/// head's status line is whole, or inside a 1xx head, is an empty reply (exit 52); one that
/// closes among the final response's headers ends the head there, which curl 8.21.0 treats
/// as a complete response, never acting on the header it ends on (<see cref="HeadActedOn" />).
/// </remarks>
internal sealed class HttpResponseHeadReader
{
    /// <summary>
    /// The number of headers curl 8.21.0 stores in one transfer - every head of its exchanges
    /// and of the hops <c>-L</c> follows, 1xx heads included, and a chunked body's trailers - a
    /// continuation line folding into the header before it: the next header fails
    /// with exit 100, <see cref="HttpTransferMessages.TooManyResponseHeaders" />
    /// (<c>MAX_HTTP_RESP_HEADER_COUNT</c>, <c>lib/headers.c</c>; measured, BL-1431 and BL-1448 Notes).
    /// </summary>
    internal const int MaximumHeaderCount = 5000;

    /// <summary>
    /// Gets how many response headers the transfer stored before this exchange's heads - an
    /// earlier hop's or a resent request's (<see cref="Curl.Protocol.Abstractions.HttpRequestOptions.ResponseHeadersStored" />) -
    /// which count toward <see cref="MaximumHeaderCount" /> before any of this exchange's
    /// (measured, BL-1448 Notes). 0 by default.
    /// </summary>
    internal int HeadersStoredBefore { get; init; }

    /// <summary>
    /// Gives how many response headers the transfer has stored once <paramref name="head" />,
    /// the final head <see cref="ReadAsync" /> returned, is stored:
    /// <see cref="HeadersStoredBefore" />, the 1xx heads' headers and the final head's.
    /// </summary>
    /// <param name="head">The final head.</param>
    /// <returns>The count.</returns>
    internal int HeadersStoredWith(HttpResponseHead head) =>
        HeadersStoredBefore + informationalHeaderCount + head.Headers.Count;

    // The defaults are made once here, in the static constructor, which the compiler does not
    // cache delegates in, so they add no branch to the instance constructor (BL-1354).
    private static readonly Action<byte[]> IgnoreLine = static _ => { };

    private static readonly Action<HttpStatusLine, HttpResponseHeader> IgnoreHeader = static (_, _) => { };

    private static readonly Func<HttpResponseHead, HttpHeadRefusal?> FindNoRefusal = static _ => null;

    private static readonly Func<bool> NeverSwitched = static () => false;

    private static readonly Func<HttpStatusLine, HttpResponseHeader, bool> DefersNoHeader = static (_, _) => false;

    private readonly HttpLineReader lines;
    private bool sawHttp1StatusLine;

    /// <summary>
    /// Initializes a new instance of the <see cref="HttpResponseHeadReader" /> class.
    /// </summary>
    /// <param name="connection">The connection the request was sent on.</param>
    internal HttpResponseHeadReader(IConnection connection)
    {
        lines = new(connection) { EndsBeforeRead = EndsAtRefusedHeader };
    }

    private readonly HttpResponseHeadBuilder builder = new();

    /// <summary>
    /// Gets a value indicating whether any byte of the response has arrived.
    /// </summary>
    internal bool HasReceived => lines.HasReceived;

    /// <summary>
    /// Gets a value indicating whether the response has begun for curl: its first line is whole, or it is an HTTP/0.9
    /// response. curl 8.24.0 counts a reused connection that dies before then as dead while idle, whatever part of
    /// the status line had arrived (measured, STD-634, BL-7499).
    /// </summary>
    internal bool HasBegun => lines.HasReadLine || isHttp09;

    private bool isHttp09;

    /// <summary>
    /// Gets a value indicating whether a <c>101 Switching Protocols</c> head was read, as an
    /// interim head before an h2c upgrade's stream 1 or as the final head, after which the
    /// connection no longer speaks HTTP/1.1 and is never reused (ADR-0050).
    /// </summary>
    internal bool SwitchedProtocols { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the final head read ended at its empty line rather than
    /// where the peer closed; curl 8.21.0 decides how the body ends only at that empty line.
    /// </summary>
    internal bool EndedAtEmptyLine { get; private set; }

    /// <summary>
    /// Gets where each head line is reported once it is accepted: one
    /// <see cref="ITransferEvents.ReportResponseHeader" /> per line, its line end included -
    /// every status line, 1xx heads' included, every header line and each head's empty line
    /// (ADR-0046). A status line is reported as received. A header line is held until the
    /// next line shows its header is whole, then reported after <see cref="HeaderReceived" />
    /// is told of the header, since curl 8.21.0 prints the <c>-v</c> lines a header causes
    /// before the header (measured, BL-468 Notes); a final head's whole headers are held
    /// further, until the head ends (<see cref="FindRefusal" />). The final head's empty line is held until
    /// <see cref="ReportHeldLines" />, since curl 8.21.0 prints the lines it decides at the
    /// end of the head before it (measured, BL-449 Notes). An HTTP/1.0 status line is
    /// preceded by <see cref="HttpConnectionInfoLines.AssumeCloseAfterBody" />.
    /// </summary>
    internal ITransferEvents Events { get; init; } = NoTransferEvents.Instance;

    /// <summary>
    /// Gets what is told of each head line right after it is reported to <see cref="Events" />,
    /// so an HTTP/2 stream's <c>--trace-config http/2</c> echo follows its <c>&lt;</c> line
    /// (<see cref="Http2FrameTrace.ResponseLineReported" />, BL-1205). By default nothing is.
    /// </summary>
    internal Action<byte[]> LineReported { get; init; } = IgnoreLine;

    /// <summary>
    /// Gets what is told of each head line right before it is reported to <see cref="Events" />,
    /// so an HTTP/3 stream's <c>--trace-config http/3</c> <c>header:</c> echo precedes its <c>&lt;</c>
    /// line (<see cref="Http3StreamTrace.ResponseLineReporting" />, BL-1208). By default nothing is.
    /// </summary>
    internal Action<byte[]> LineReporting { get; init; } = IgnoreLine;

    /// <summary>
    /// Gets what is told of each head's status line, 1xx heads' included, right after the line
    /// is reported to <see cref="Events" />, so a redirect's <c>Need to rewind upload for next
    /// request</c> follows it (BL-1213). By default nothing is.
    /// </summary>
    internal Action<HttpStatusLine>? StatusLineReported { get; init; }

    /// <summary>
    /// Gets what is told of each header of every head, 1xx heads' included, once it is whole -
    /// its continuation lines folded in - just before its lines are reported to
    /// <see cref="Events" />; a header whose head fails before it is whole is never told, nor
    /// the last header of a final head the peer closed among its headers (<see cref="HeadActedOn" />).
    /// It is told with the status line of the head the header belongs to.
    /// </summary>
    internal Action<HttpStatusLine, HttpResponseHeader> HeaderReceived { get; init; } = IgnoreHeader;

    /// <summary>
    /// Gets what finds the header of a final head that curl 8.21.0 refuses while it reads the
    /// head (<see cref="HttpResponseBodyReader.FindHeadRefusal" />), or <see langword="null" />
    /// when it refuses none. The final head's whole headers are held until the head ends or
    /// fails so it can be asked once of them - and, before a read from the connection, of the
    /// headers whole by then, when more are whole than it was last asked of, so a head the
    /// peer holds open after a refused header ends there (<see cref="EndsAtRefusedHeader" />);
    /// then those before the refused header are released
    /// and neither it nor any line after it is told to <see cref="HeaderReceived" /> or reported
    /// to <see cref="Events" />, the head's empty line included, since curl 8.21.0 stops reading
    /// the head at the refused header (measured, BL-475 Notes).
    /// </summary>
    internal Func<HttpResponseHead, HttpHeadRefusal?> FindRefusal { get; init; } = FindNoRefusal;

    /// <summary>
    /// Gets a value indicating whether the heads are an HTTP/2 or HTTP/3 stream's, as
    /// <see cref="Http2StreamConnection" /> and <see cref="Http3StreamConnection" /> write them, whose status lines are parsed with
    /// <see cref="HttpStatusLine.ParseHttp2OrHttp3" /> rather than as HTTP/1.x.
    /// </summary>
    internal bool IsHttp2OrHttp3 { get; init; }

    /// <summary>
    /// Gets a value indicating whether the request asked to upgrade to h2c
    /// (<see cref="HttpH2cUpgradeConnection" />), so a <c>101</c> head is an interim one before
    /// stream 1's response. Otherwise curl 8.22.0 takes an unsolicited <c>101</c> as the final
    /// head and the bytes after it as its body (CGR-070, measured, BL-3599 Notes).
    /// </summary>
    internal bool AsksH2cUpgrade { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>--http0.9</c> accepts an HTTP/0.9 response: when the
    /// first bytes cannot begin <c>HTTP/</c>, <see cref="ReadAsync" /> gives a head with
    /// <see cref="HttpStatusLine.Http09" />, no headers and no head bytes, and every byte read
    /// is the body, which runs to close; nothing is reported to <see cref="Events" />, as
    /// curl 8.21.0 writes no header and no <c>-v</c> line for it (measured, BL-1275 Notes).
    /// Otherwise such bytes fail with exit 1.
    /// </summary>
    internal bool AcceptsHttp09 { get; init; }

    /// <summary>
    /// Gets the <c>CURLOPT_HTTP200ALIASES</c> status lines: an HTTP/1.x status line beginning with
    /// one (<see cref="HttpStatusLine.MatchesAlias" />) is taken as <c>HTTP/1.0 200</c>, and bytes
    /// that can still begin one are not HTTP/0.9, as curl 8.22.0's <c>checkhttpprefix</c> takes them.
    /// Empty by default.
    /// </summary>
    internal IReadOnlyList<string> Http200Aliases
    {
        get => lines.Http200Aliases;
        init => lines.Http200Aliases = value;
    }

    /// <summary>
    /// Gets a value indicating whether the request is a HEAD (<c>-I</c>), which an HTTP/0.9
    /// answer cannot satisfy even when <see cref="AcceptsHttp09" /> is set.
    /// </summary>
    internal bool IsHeadRequest { get; init; }

    /// <summary>
    /// Gets a value indicating whether <c>--ignore-content-length</c> leaves Content-Length
    /// unread, so no <see cref="HttpConnectionInfoLines.OverflowContentLength" /> line is written.
    /// </summary>
    internal bool IgnoresContentLength { get; init; }

    /// <summary>
    /// Gets a value indicating whether the connection goes through an HTTP proxy, so a
    /// <c>Proxy-Connection</c> header may draw <see cref="HttpConnectionInfoLines.Http10ProxyKeepAlive" />
    /// or <see cref="HttpConnectionInfoLines.Http11ProxyClose" /> (BL-1430).
    /// </summary>
    internal bool IsThroughHttpProxy { get; init; }

    /// <summary>
    /// Gets what tells, before each status line is parsed, whether the connection has switched
    /// to HTTP/2 after an h2c upgrade's <c>101</c> (<see cref="HttpH2cUpgradeConnection.IsUpgraded" />),
    /// so the line is an HTTP/2 stream's as for <see cref="IsHttp2OrHttp3" />. By default it never has.
    /// </summary>
    internal Func<bool> IsSwitchedToHttp2 { get; init; } = NeverSwitched;

    /// <summary>
    /// Gets what tells whether an earlier response on the connection was HTTP/1.x
    /// (<see cref="Http1VersionSeen" />), so an HTTP/2 status line now is a version mismatch.
    /// </summary>
    internal Func<bool> HttpVersionSeenBefore { get; init; } = NeverSwitched;

    /// <summary>
    /// Gets what decides, for each whole header of a final head that curl acts on, whether it
    /// and every header after it are deferred when the head is released: neither told to
    /// <see cref="HeaderReceived" /> nor reported until <see cref="ReleaseDeferredHeaders" />
    /// (or <see cref="ReportHeldLines" />), so the lines answering the head's challenges land
    /// before the header that caused them, as curl 8.21.0 writes a Negotiate context's failure
    /// (measured, BL-843 Notes). By default no header is deferred.
    /// </summary>
    internal Func<HttpStatusLine, HttpResponseHeader, bool> DefersFrom { get; init; } = DefersNoHeader;

    /// <summary>
    /// Gets a value indicating whether <see cref="ReadAsync" /> holds the final head's whole headers for
    /// <see cref="WriteHeadReportingEachHeaderFirstAsync" />, which writes the head while it reports them; a caller
    /// with a header output sets it.
    /// </summary>
    internal bool LeavesFinalHeadHeld { get; init; }

    /// <summary>
    /// Gets the refused header of the final head <see cref="ReadAsync" /> read, as
    /// <see cref="FindRefusal" /> found it, or <see langword="null" /> when none was refused.
    /// </summary>
    internal HttpHeadRefusal? Refusal { get; private set; }

    private readonly List<byte[]> heldHeaderLines = [];

    private readonly List<HeldHeader> heldHeaders = [];

    private readonly List<HeldHeader> deferredHeaders = [];

    private string? heldHeaderInfoLine;

    private bool holdsWholeHeaders;

    private HttpStatusLine? headStatusLine;

    private int wholeHeadersAsked;

    private bool endedAtRefusedHeader;

    private bool lastHeaderShownWhole;

    private byte[]? heldEmptyLine;

    private int informationalHeaderCount;

    /// <summary>
    /// The lines <c>-v</c> shows of a head the close cut off that are no part of it: the unfinished line, or the
    /// header curl dropped (BL-7139).
    /// </summary>
    private readonly List<byte[]> cutOffLines = [];

    /// <summary>The <c>-v</c> line after <see cref="cutOffLines" />, or <see langword="null" /> for none.</summary>
    private string? cutOffInfoLine;

    // What came of a status line refused as not beginning HTTP/.
    private byte[] refusedStatusBytes = [];

    // The whole header line held while the byte after it is awaited, and whether it has no colon.
    private byte[]? lineHeld;

    private bool heldLineIsColonless;

    // Whether the read is among a head's header lines, where an unfinished line can be a header (BL-7443).
    private bool readingHeaderLines;

    // What -v shows after the -m timeout message (CutHeadByTimeout), and the line after it, if any.
    private readonly List<byte[]> linesCutByTimeout = [];

    private string? infoLineCutByTimeout;

    private bool headCutByTimeout;

    private HttpTransferException? deferredCodeRefusal;

    /// <summary>
    /// Reports the lines <see cref="ReadAsync" /> still holds, once: the whole headers of a
    /// final head a failure cut off, each after <see cref="HeaderReceived" /> is told of it, then
    /// those of a header a failure cut off before it was whole, then the final head's empty
    /// line, and what <c>-v</c> shows of a line the close cut off. Does nothing when none is held.
    /// </summary>
    internal void ReportHeldLines()
    {
        ReleaseHeldHeaders();
        ReleaseDeferredHeaders();
        ReportHeldHeaderLines();
        if (heldEmptyLine is { } bytes)
        {
            heldEmptyLine = null;
            ReportLine(bytes);
        }

        ReportCutOffLines();
    }

    /// <summary>
    /// Gets the headers curl has stored of a head <c>-m</c> cut: the earlier heads' and this one's, a header still
    /// awaiting a continuation included (<c>%{num_headers}</c>, measured against curl 8.24.0, BL-7401).
    /// </summary>
    internal int HeadersStoredSoFar => HeadersStoredBefore + informationalHeaderCount + builder.HeaderCountWithPending;

    /// <summary>Gets the headers of a head <c>-m</c> cut, as <c>%{num_headers}</c> and <c>%header{}</c> read them.</summary>
    internal IReadOnlyList<KeyValuePair<string, string>> HeadersSoFar => [.. builder.HeadersWithPending.Select(header => KeyValuePair.Create(header.Name, header.Value))];

    /// <summary>
    /// Ends a head <c>-m</c> cut as curl 8.24.0 does (measured, BL-7401, BL-7444): a line no later byte showed whole,
    /// colon-less or not, is kept for <see cref="ReportLinesCutByTimeout" />, after the timeout message; a header line
    /// ending in a carriage return joins the head (BL-7443), and an unfinished line starting with a blank drops the
    /// header it would have folded into. Only the first call does anything.
    /// </summary>
    internal void CutHeadByTimeout()
    {
        if (headCutByTimeout)
        {
            return;
        }

        headCutByTimeout = true;
        byte[] unfinishedLine = lines.TakeRemaining();
        SizeOfCutHead = HttpContentLength.OfCutHead(builder.StatusCode, HeadersActedOn(lineHeld ?? unfinishedLine), IgnoresContentLength);
        if (lineHeld is { } held)
        {
            lineHeld = null;
            HoldCutOffHeldLine(held, unfinishedLine);
        }
        else
        {
            HoldLinesNotShownWhole(unfinishedLine);
        }

        linesCutByTimeout.AddRange(cutOffLines);
        infoLineCutByTimeout ??= cutOffInfoLine;
        ForgetCutOffLines();
    }

    /// <summary>
    /// Gets the size curl has of a head <c>-m</c> cut, the "out of N bytes" of its message, or
    /// <see langword="null" /> for none; set by <see cref="CutHeadByTimeout" />.
    /// </summary>
    internal long? SizeOfCutHead { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a header curl acted on was a <c>Content-Length</c> too large
    /// to hold, which curl answers by not keeping the connection.
    /// </summary>
    internal bool ReadOverflowingContentLength { get; private set; }

    // curl acts on a header once a byte that does not continue it follows.
    private IReadOnlyList<HttpResponseHeader> HeadersActedOn(byte[] following) =>
        following is [not (byte)' ' and not (byte)'\t', ..] ? builder.HeadersWithPending : builder.WholeHeaders;

    /// <summary>Reports, after the <c>-m</c> timeout message, the lines <see cref="CutHeadByTimeout" /> kept for it, once.</summary>
    internal void ReportLinesCutByTimeout()
    {
        CutHeadByTimeout();
        if (linesCutByTimeout.Count > 0)
        {
            ReportHeaderLines(linesCutByTimeout, null);
        }

        if (infoLineCutByTimeout is not null)
        {
            Events.ReportInfo(infoLineCutByTimeout);
        }

        linesCutByTimeout.Clear();
        infoLineCutByTimeout = null;
    }

    // With no unfinished line the pending header is the last thing curl shows; a blank one drops it; any other shows it
    // whole, so only the unfinished line is left.
    private void HoldLinesNotShownWhole(byte[] unfinishedLine)
    {
        byte[] unfinished = readingHeaderLines ? KeepLineCutAfterCarriageReturn(unfinishedLine) : unfinishedLine;
        if (unfinished.Length == 0)
        {
            cutOffLines.AddRange(heldHeaderLines);
            heldHeaderLines.Clear();
            heldHeaderInfoLine = null;
        }
        else if (HttpLine.IsBlank((char)unfinished[0]))
        {
            DropHeaderTheCloseLeftFolding(unfinished);
        }
        else
        {
            cutOffLines.Add(unfinished);
            cutOffInfoLine = InfoLineAfterCutLine(unfinished);
        }
    }

    // curl takes a header line cut after its carriage return as the head's last header (BL-7443); gives what of the
    // unfinished line is still no part of the head.
    private byte[] KeepLineCutAfterCarriageReturn(byte[] unfinishedLine)
    {
        if (!IsHeaderCutAfterCarriageReturn(unfinishedLine))
        {
            return unfinishedLine;
        }

        HttpLine line = HttpLine.SplitKeepingCarriageReturns(unfinishedLine);
        bool folds = builder.FoldsIntoPendingHeader(line);
        builder.AddCutLine(line);
        HoldHeaderLine(headStatusLine!, unfinishedLine, line, folds);
        return [];
    }

    // A header line has a colon or continues one; a lone carriage return begins the head's empty line.
    private bool IsHeaderCutAfterCarriageReturn(byte[] unfinishedLine) =>
        unfinishedLine is [.., _, (byte)'\r']
            && (HttpLine.IsBlank((char)unfinishedLine[0]) ? builder.HeaderCountWithPending > 0 : unfinishedLine.Contains((byte)':'));

    // A status line or a colon-less header line cut after its carriage return is curl's "Invalid response header".
    private static string? InfoLineAfterCutLine(byte[] cutLine) =>
        cutLine is [.., _, (byte)'\r'] ? HttpTransferMessages.InvalidResponseHeader : null;
    /// <summary>Reports <see cref="cutOffLines" /> and <see cref="cutOffInfoLine" />, and holds neither after.</summary>
    private void ReportCutOffLines()
    {
        foreach (byte[] line in cutOffLines)
        {
            Events.ReportResponseHeader(line);
        }

        if (cutOffInfoLine is not null)
        {
            Events.ReportInfo(cutOffInfoLine);
        }

        ForgetCutOffLines();
    }

    private void ForgetCutOffLines()
    {
        cutOffLines.Clear();
        cutOffInfoLine = null;
    }

    /// <summary>
    /// Reports the last header of a final head the peer closed among its headers, which
    /// <see cref="ReadAsync" /> holds (<see cref="ReleaseHeadBeforeRefusal" />); does nothing for
    /// a head that ended at its empty line, whose held lines wait for <see cref="ReportHeldLines" />.
    /// </summary>
    internal void ReportHeaderHeldAtClose()
    {
        if (!EndedAtEmptyLine)
        {
            ReportHeldLines();
        }
    }

    /// <summary>
    /// Reads the response head.
    /// </summary>
    /// <param name="cancellationToken">Cancels every read.</param>
    /// <returns>The final response's head.</returns>
    /// <exception cref="HttpTransferException">
    /// The response is not HTTP/1.x (exit 1), a head line is malformed (exit 8), the peer
    /// closed before a final head (exit 52), a read failed or the heads grew too large in
    /// total (exit 56), or one line grew too large (exit 100) - unless a whole header of the
    /// final head before the failure is refused, when the head is returned with its
    /// <see cref="Refusal" /> instead.
    /// </exception>
    internal async ValueTask<HttpResponseHead> ReadAsync(CancellationToken cancellationToken)
    {
        if (!interimHeadRead && await ReadHttp09HeadAsync(cancellationToken).ConfigureAwait(false) is { } http09)
        {
            return http09;
        }

        bool afterInterimHead = interimHeadRead;
        while (true)
        {
            if (await ReadOneHeadAsync(afterInterimHead, cancellationToken).ConfigureAwait(false) is { } head)
            {
                return head;
            }

            afterInterimHead = true;
        }
    }

    private bool interimHeadRead;

    /// <summary>
    /// Reads one 1xx head and reports its lines, so a <c>-v</c> line printed after it (the body
    /// sent on its <c>100 Continue</c>) follows it, as curl 8.22.0 prints them (measured, BL-4932).
    /// A later <see cref="ReadAsync" /> carries on after it, as if it had read it itself. Only for a
    /// head whose status line is known to be a 1xx one, so never HTTP/0.9.
    /// </summary>
    /// <param name="cancellationToken">Cancels every read.</param>
    /// <returns>A task that completes when the head has been read.</returns>
    /// <exception cref="HttpTransferException">As <see cref="ReadAsync" /> throws it.</exception>
    internal async ValueTask ReadInterimHeadAsync(CancellationToken cancellationToken)
    {
        await ReadOneHeadAsync(false, cancellationToken).ConfigureAwait(false);
        interimHeadRead = true;
    }

    /// <summary>
    /// Reads one head: gives it when it is the final one (or ends at a refused header), and
    /// <see langword="null" /> for a 1xx head, which the caller reads past.
    /// </summary>
    private async ValueTask<HttpResponseHead?> ReadOneHeadAsync(bool afterInterimHead, CancellationToken cancellationToken)
    {
        HttpStatusLine statusLine = await ReadStatusLineAfterAsync(afterInterimHead, cancellationToken).ConfigureAwait(false);
        await WriteInterimStatusLineAsync(statusLine, cancellationToken).ConfigureAwait(false);
        bool closed;
        try
        {
            closed = await ReadHeaderLinesAsync(statusLine, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpTransferException failure)
        {
            return HeadBeforeRefusalOrThrow(statusLine, failure);
        }

        ThrowDeferredCodeRefusal();
        bool endsCleanly = closed && IsCompleteWhenCut(statusLine);
        if (endsCleanly || !IsInterim(statusLine))
        {
            EndedAtEmptyLine = !closed;
            HttpResponseHead head = builder.Build(statusLine, closed ? [] : lines.TakeRemaining());
            head.EndsCleanlyAtClose = endsCleanly;
            head.IsCutByClose = closed;
            Refusal = FindRefusalOrTooMany(HeadWholeAt(head, closed));
            ReleaseHeadBeforeRefusal();
            return head;
        }

        if (closed)
        {
            ReportCutOffLines();
            throw EmptyReply();
        }

        InterimHeadsRead++;
        await WriteInterimLinesAsync(statusLine, builder.HeadLengthSoFar, cancellationToken).ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Gets what writes the heads' next bytes to the header output each time a line of a 1xx head has been read and
    /// reported, so that it is written when it arrives and not with the final head, as curl 8.24.0 writes it (measured,
    /// BL-7383, BL-7419); by default nothing.
    /// </summary>
    internal Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> WriteInterimHead { get; init; } = WriteNothing;

    private static readonly Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> WriteNothing = static (_, _) => ValueTask.CompletedTask;

    /// <summary>Gets how many 1xx heads have been read.</summary>
    internal int InterimHeadsRead { get; private set; }

    /// <summary>Gets how many of the heads' bytes the header output has taken, which no later write of the heads repeats.</summary>
    internal int HeadBytesWritten { get; private set; }

    private ValueTask WriteInterimStatusLineAsync(HttpStatusLine statusLine, CancellationToken cancellationToken) =>
        IsInterim(statusLine) ? WriteInterimLinesAsync(statusLine, builder.HeadLengthSoFar, cancellationToken) : ValueTask.CompletedTask;

    /// <summary>
    /// Gives <see cref="WriteInterimHead" /> the lines of a 1xx head up to <paramref name="end" /> bytes of the heads that it
    /// has not had. A write that fails fails the transfer with that head's status and the bytes and headers of the
    /// lines before the failed one, and leaves every later line unreported (curl 8.24.0, BL-7419).
    /// </summary>
    /// <exception cref="HttpTransferException">The header output failed the write (exit 23).</exception>
    private async ValueTask WriteInterimLinesAsync(HttpStatusLine statusLine, int end, CancellationToken cancellationToken)
    {
        int start = HeadBytesWritten;
        HeadBytesWritten = end;
        try
        {
            await WriteInterimHead(builder.HeadBytesBetween(start, end), cancellationToken).ConfigureAwait(false);
        }
        catch (HttpTransferException failure)
        {
            DropHeldLines();
            HeadBytesWritten = start + failure.HeadBytesWrittenBeforeFailure;
            failure.HeadBytesBeforeFailure = builder.HeadBytesBetween(0, HeadBytesWritten);
            failure.InformationalHeadersWritten = builder.HeadersBefore(HeadBytesWritten);
            failure.StatusLineBeforeFailure = statusLine;
            failure.HeadersStoredBeforeFailure = HeadersStoredBefore + informationalHeaderCount;
            throw;
        }
    }

    /// <summary>
    /// Whether curl 8.24.0 takes a head the peer's close cut off as complete and succeeds with it (measured,
    /// BL-7127): any head, except a <c>1xx</c> one, <c>101</c> included, that a lone carriage return ended, or that
    /// holds a header and was closed between lines; that one is an empty reply. An HTTP/2 or HTTP/3 stream writes
    /// its head whole, so only an HTTP/1.x head is ever cut.
    /// </summary>
    private bool IsCompleteWhenCut(HttpStatusLine statusLine) => !(statusLine.IsInformational && closeEmptiesInformationalHead);

    private bool closeEmptiesInformationalHead;

    /// <summary>
    /// Gives the part of the final head <see cref="ReadAsync" /> read that curl 8.21.0 acts on -
    /// frames the body by, decides the connection's reuse by, follows a redirect by: all of it,
    /// unless the peer closed among its headers with none refused and no byte of a next line
    /// after the last header, when the last header is left out. It is still reported, written
    /// and counted, but curl acts on a header only once a byte of the next line shows it whole,
    /// so never on the one the head ends on at close (measured, BL-483 Notes), and does act on
    /// one an unfinished line after it shows whole (measured, BL-3556 Notes).
    /// </summary>
    /// <param name="head">The head <see cref="ReadAsync" /> returned, cut before any <see cref="Refusal" />.</param>
    /// <returns>The head curl acts on.</returns>
    internal HttpResponseHead HeadActedOn(HttpResponseHead head) =>
        EndedAtEmptyLine || lastHeaderShownWhole || Refusal is not null ? head : HeadBeforeLastHeader(head);

    /// <summary>
    /// Gives a head the peer closed among its headers without its last header, the one curl
    /// 8.21.0 never acts on (<see cref="HeadActedOn" />).
    /// </summary>
    private static HttpResponseHead HeadBeforeLastHeader(HttpResponseHead head) =>
        head.Headers.Count == 0 ? head : head.Before(head.Headers.Count - 1);

    /// <summary>
    /// Gives the whole headers of a final head <see cref="ReadAsync" /> read, for
    /// <see cref="FindRefusalOrTooMany" />: all of them, unless the peer closed among them before
    /// any byte of a next line showed the last one whole and none was refused before the close.
    /// </summary>
    private HttpResponseHead HeadWholeAt(HttpResponseHead head, bool closed) =>
        closed && !endedAtRefusedHeader && !lastHeaderShownWhole ? HeadBeforeLastHeader(head) : head;

    /// <summary>
    /// Handles a head that failed before it ended: asks <see cref="FindRefusal" /> of the whole
    /// headers held so far and, when it refuses one, releases those before it, drops the rest
    /// and the header line the failure cut off, and gives the head as read, since curl 8.21.0
    /// stops reading the head at the refused header and so never reaches the later failure
    /// (measured, BL-479 Notes). A 1xx head holds no whole headers, so nothing in it is refused.
    /// </summary>
    /// <param name="statusLine">The failed head's status line.</param>
    /// <param name="failure">What failed the head.</param>
    /// <returns>The head, whose <see cref="Refusal" /> the caller fails with.</returns>
    /// <exception cref="HttpTransferException"><paramref name="failure" />, when no held header is refused.</exception>
    private HttpResponseHead HeadBeforeRefusalOrThrow(HttpStatusLine statusLine, HttpTransferException failure)
    {
        if (failure.InformationalHeadersWritten is not null)
        {
            // The header output failed, not the head: the failure already says how far it got.
            throw failure;
        }

        HttpResponseHead read = builder.Build(statusLine, []);
        HttpResponseHead head = new(statusLine, [.. heldHeaders.Select(held => held.Header)], read.HeadBytes, ReadOnlyMemory<byte>.Empty);
        failure.HeadBytesBeforeFailure = builder.HeadBytesWithPendingHeader();
        failure.StatusLineBeforeFailure = statusLine;
        failure.HeadersStoredBeforeFailure = HeadersStoredBefore + informationalHeaderCount + builder.HeaderCountWithPending;
        Refusal = FindRefusalOrTooMany(head);
        if (Refusal is null)
        {
            if (failure.Message == HttpTransferMessages.HeaderWithoutColon)
            {
                ReleaseHeldHeaders();
            }

            throw failure;
        }

        heldHeaderLines.Clear();
        heldHeaderInfoLine = null;
        ReleaseHeadBeforeRefusal();
        return head;
    }

    /// <summary>
    /// Decides, before a read from the connection, whether the final head ends here because a
    /// header already whole is refused: curl 8.21.0 refuses a header as soon as a byte of the
    /// next line shows it is whole - a first byte that is not a blank, since a blank would fold
    /// the next line into it - and does not wait for the rest of the head, while a refused
    /// header with nothing after it yet waits for the peer (measured, BL-480 Notes). Asks
    /// <see cref="FindRefusal" /> only when more headers are whole than it was last asked of,
    /// so a head that arrives before its reader waits for it is never asked here, and each read
    /// at most once. The head then ends as if the peer
    /// had closed, and <see cref="ReadAsync" /> finds the refusal again in the head it builds.
    /// </summary>
    /// <param name="unfinishedLine">The bytes of the line after the last one read, so far.</param>
    /// <returns><see langword="true" /> when a whole header of the final head is refused.</returns>
    private bool EndsAtRefusedHeader(ReadOnlySpan<byte> unfinishedLine)
    {
        bool pendingIsWhole = ShowsPendingHeaderWhole(unfinishedLine);
        int wholeHeaders = heldHeaders.Count + (pendingIsWhole ? 1 : 0);
        if (!holdsWholeHeaders || wholeHeaders == wholeHeadersAsked)
        {
            return false;
        }

        wholeHeadersAsked = wholeHeaders;
        List<HttpResponseHeader> headers = [.. heldHeaders.Select(held => held.Header)];
        if (pendingIsWhole)
        {
            headers.Add(builder.PendingHeader);
        }

        endedAtRefusedHeader = FindRefusalOrTooMany(new HttpResponseHead(headStatusLine!, headers, ReadOnlyMemory<byte>.Empty, ReadOnlyMemory<byte>.Empty)) is not null;
        return endedAtRefusedHeader;
    }

    /// <summary>
    /// Finds the header of a final head curl 8.21.0 refuses: the first that
    /// <see cref="FindRefusal" /> refuses among those within <see cref="MaximumHeaderCount" />,
    /// counting <see cref="HeadersStoredBefore" /> and the 1xx heads' headers before them, or else the first past it, refused with exit
    /// 100 and its lines still reported (<see cref="HttpHeadRefusal.ReportsRefusedHeaderLines" />).
    /// </summary>
    private HttpHeadRefusal? FindRefusalOrTooMany(HttpResponseHead head)
    {
        int allowed = MaximumHeaderCount - HeadersStoredBefore - informationalHeaderCount;
        if (head.Headers.Count <= allowed)
        {
            return FindRefusal(head);
        }

        HttpResponseHead counted = new(head.StatusLine, [.. head.Headers.Take(allowed)], head.HeadBytes, head.BodyPrefix);
        return FindRefusal(counted) ?? new HttpHeadRefusal(allowed, TooManyHeaders()) { ReportsRefusedHeaderLines = true };
    }

    private static HttpTransferException TooManyHeaders() =>
        new(CurlExitCode.TooLarge, HttpTransferMessages.TooManyResponseHeaders) { InfoLines = [HttpTransferMessages.TooManyResponseHeaders] };

    /// <summary>
    /// Determines whether the unfinished line shows the header whose lines are held is whole:
    /// it has begun, and not with a blank that would fold it into that header.
    /// </summary>
    private bool ShowsPendingHeaderWhole(ReadOnlySpan<byte> unfinishedLine) =>
        heldHeaderLines.Count > 0 && unfinishedLine.Length > 0 && !HttpLine.IsBlank((char)unfinishedLine[0]);

    /// <summary>Tells <see cref="LineReporting" /> of one head line, reports it to <see cref="Events" />, then tells <see cref="LineReported" /> of it.</summary>
    private void ReportLine(byte[] bytes)
    {
        LineReporting(bytes);
        Events.ReportResponseHeader(bytes);
        LineReported(bytes);
    }

    /// <summary>
    /// Fails a reply the peer closed before a final head, carrying the 1xx heads read before it,
    /// which curl 8.22.0 has already written to <c>-i</c>'s output (upstream test158, BL-2867).
    /// Their last status line goes with them, so <c>-w</c> reports its code and size (BL-5336).
    /// </summary>
    private HttpTransferException EmptyReply() =>
        new(CurlExitCode.GotNothing, HttpTransferMessages.EmptyReply) { HeadBytesBeforeFailure = builder.HeadBytesSoFar(), StatusLineBeforeFailure = headStatusLine };

    /// <summary>
    /// Gives the head of an HTTP/0.9 response <see cref="AcceptsHttp09" /> accepts, its bytes
    /// so far the start of the body, or <see langword="null" /> when HTTP/0.9 is not accepted
    /// or the response can still begin <c>HTTP/</c>. A HEAD request's HTTP/0.9 answer fails
    /// with exit 8 and <c>Weird server reply</c>, as curl fails it (upstream test1144, BL-1805, BL-2005),
    /// unless it is a single line or less: then exit 52 and <c>Empty reply from server</c> (CGR-203, BL-3732).
    /// </summary>
    /// <exception cref="HttpTransferException">The answer is HTTP/0.9 and <see cref="IsHeadRequest" /> is set (exit 8).</exception>
    // The close came before a whole status line: what came of it is shown, and one cut after its carriage return is
    // curl's "Invalid response header" rather than its empty reply (measured, BL-7402).
    private HttpTransferException EndedInStatusLine()
    {
        byte[] cutLine = lines.TakeRemaining();
        if (cutLine.Length == 0)
        {
            return EmptyReply();
        }

        Events.ReportResponseHeader(cutLine);
        if (!IsStatusLineCutAfterCarriageReturn(cutLine))
        {
            return EmptyReply();
        }

        Events.ReportInfo(HttpTransferMessages.InvalidResponseHeader);
        return new(CurlExitCode.GotNothing, HttpTransferMessages.InvalidResponseHeader) { HeadBytesBeforeFailure = builder.HeadBytesSoFar(), StatusLineBeforeFailure = headStatusLine };
    }

    private static bool IsStatusLineCutAfterCarriageReturn(ReadOnlySpan<byte> cutLine) =>
        cutLine.StartsWith("HTTP/"u8) && cutLine[^1] == (byte)'\r';

    private async ValueTask<HttpResponseHead?> ReadHttp09HeadAsync(CancellationToken cancellationToken)
    {
        if (!AcceptsHttp09 || IsHttp2OrHttp3 || !await lines.BeginsOtherThanHttpAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        isHttp09 = true;
        if (IsHeadRequest)
        {
            throw await lines.HasBytesAfterFirstLineAsync(cancellationToken).ConfigureAwait(false)
                ? new HttpTransferException(CurlExitCode.WeirdServerReply, HttpTransferMessages.WeirdServerReply)
                : EmptyReply();
        }

        EndedAtEmptyLine = true;
        return new HttpResponseHead(HttpStatusLine.Http09(), [], ReadOnlyMemory<byte>.Empty, lines.TakeRemaining());
    }

    /// <summary>
    /// Gets the bytes of every head line read so far, 1xx heads included, a header still waiting for a line that may
    /// fold into it included: what curl 8.24.0 has written to <c>-D</c> when <c>-m</c> ends the read (STD-540).
    /// </summary>
    internal byte[] HeadBytesReceived => builder.HeadBytesWithPendingHeader();

    /// <summary>
    /// Reads a status line; after a 1xx head, bytes that cannot begin one are a weird server
    /// reply (exit 8, <c>Invalid status line</c>) rather than an HTTP/0.9 response (exit 1), as
    /// curl 8.21.0 fails them (upstream test1480, BL-1805), carrying the 1xx heads read before,
    /// which curl 8.22.0 has already written to <c>-i</c>'s output (measured, BL-3280 Notes). Every other failure of
    /// the status line after a 1xx head carries them too (curl 8.24.0, STD-540).
    /// </summary>
    /// <param name="afterInterimHead">Whether a 1xx head came before.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    private async ValueTask<HttpStatusLine> ReadStatusLineAfterAsync(bool afterInterimHead, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadStatusLineAsync(afterInterimHead, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpTransferException failure) when (afterInterimHead && failure.Message == HttpTransferMessages.Http09NotAllowed)
        {
            throw new HttpTransferException(CurlExitCode.WeirdServerReply, HttpTransferMessages.InvalidStatusLine)
            {
                HeadBytesBeforeFailure = [.. builder.HeadBytesSoFar(), .. BeginsAsALineEnding(refusedStatusBytes) ? refusedStatusBytes : []],
                StatusLineBeforeFailure = headStatusLine,
                ContentTypeBeforeFailure = builder.ContentType,
            };
        }
        catch (HttpTransferException failure) when (afterInterimHead && failure.StatusLineBeforeFailure is null)
        {
            failure.HeadBytesBeforeFailure = builder.HeadBytesSoFar();
            failure.StatusLineBeforeFailure = headStatusLine;
            failure.HeadersStoredBeforeFailure = HeadersStoredBefore + informationalHeaderCount;
            throw;
        }
    }

    /// <summary>
    /// Parses a status line as an HTTP/2 or HTTP/3 stream's when the heads are one's; else fails
    /// one naming HTTP/2 or HTTP/3 over HTTP/1.x (<see cref="HttpStatusLine.NamesHttp2OrHttp3" />) as an HTTP/2-built
    /// curl does on every platform (upstream test1704, measured, BL-2715 and BL-3270 Notes); and else parses
    /// it as HTTP/1.x.
    /// </summary>
    /// <exception cref="HttpTransferException">The line is refused or malformed.</exception>
    private HttpStatusLine ParseStatusLine(string line)
    {
        if (IsHttp2OrHttp3 || IsSwitchedToHttp2())
        {
            return HttpStatusLine.ParseHttp2OrHttp3(line);
        }

        if (HttpStatusLine.MatchesAlias(line, Http200Aliases))
        {
            return HttpStatusLine.Http200Alias();
        }

        if (HttpStatusLine.NamesHttp2OrHttp3(line))
        {
            throw HttpStatusLine.RefusalOverHttp1(line, IsWithoutHttp2());
        }

        sawHttp1StatusLine = true;
        return HttpStatusLine.Parse(line);
    }

    /// <summary>
    /// Tells whether this first HTTP/2 status line over HTTP/1.x comes from a curl built without
    /// HTTP/2 (Schannel on Windows): no h2c upgrade was asked and no HTTP/1.x response was seen on
    /// the connection yet, since a later one is a version mismatch (exit 8) as upstream test471 says.
    /// </summary>
    private bool IsWithoutHttp2() =>
        OperatingSystem.IsWindows() && !AsksH2cUpgrade && !sawHttp1StatusLine && !HttpVersionSeenBefore();

    /// <summary>
    /// Parses a status line as <see cref="ParseStatusLine" /> does, except that a status code
    /// below 100 is not refused yet but held in <see cref="deferredCodeRefusal" />: curl 8.22.0
    /// reads and writes the whole head first, then fails with exit 1 and that code as
    /// <c>%{http_code}</c> (measured, BL-3646 Notes). An empty line refused as HTTP/0.9 carries
    /// its bytes, which curl 8.22.0 writes to <c>-i</c>'s output before failing (measured,
    /// BL-3646 Notes).
    /// </summary>
    private HttpStatusLine ParseStatusLineOrDeferCodeRefusal(byte[] bytes, string line)
    {
        try
        {
            return ParseStatusLine(line);
        }
        catch (HttpTransferException refusal) when (refusal.StatusLineBeforeFailure is { } statusLine)
        {
            deferredCodeRefusal = refusal;
            return statusLine;
        }
        catch (HttpTransferException refusal) when (bytes is [(byte)'\n'] or [(byte)'\r', (byte)'\n'])
        {
            refusal.HeadBytesBeforeFailure = bytes;
            throw;
        }
    }

    /// <summary>
    /// Throws the refusal <see cref="ParseStatusLineOrDeferCodeRefusal" /> held once its head is
    /// read, carrying the heads read so far; does nothing when none is held.
    /// </summary>
    private void ThrowDeferredCodeRefusal()
    {
        if (deferredCodeRefusal is { } refusal)
        {
            refusal.HeadBytesBeforeFailure = builder.HeadBytesSoFar();
            throw refusal;
        }
    }

    /// <summary>
    /// Decides whether a head is an interim one another head follows: a 1xx, except a
    /// <c>101</c> on HTTP/1.x that no h2c upgrade asked for, which curl 8.22.0 takes as final
    /// (<see cref="AsksH2cUpgrade" />).
    /// </summary>
    private bool IsInterim(HttpStatusLine statusLine) =>
        statusLine.IsInformational && (statusLine.StatusCode != 101 || AsksH2cUpgrade || IsHttp2OrHttp3);

    private async ValueTask<HttpStatusLine> ReadStatusLineAsync(bool afterInterimHead, CancellationToken cancellationToken)
    {
        byte[] bytes = await ReadStatusLineBytesReportingCutOffRefusalAsync(afterInterimHead, cancellationToken).ConfigureAwait(false) ?? throw EndedInStatusLine();
        HttpLine line = HttpLine.SplitKeepingCarriageReturns(bytes);
        HttpStatusLine statusLine = ParseStatusLineReportingHttp09Refusal(bytes, line.Content, afterInterimHead);
        RefuseCarriageReturnAfter(statusLine, line);
        SwitchedProtocols |= statusLine.StatusCode == 101;
        StartHeadKeepingStatusLine(statusLine, line);
        if (statusLine.Version == System.Net.HttpVersion.Version10)
        {
            Events.ReportInfo(HttpConnectionInfoLines.AssumeCloseAfterBody);
        }

        ReportLine(bytes);
        StatusLineReported?.Invoke(statusLine);
        return statusLine;
    }

    /// <summary>
    /// Reads a status line's bytes; when the bytes read so far cannot begin one and the line is cut off before its line feed,
    /// first writes the <c>-v</c> lines curl 8.23.0 writes: the refusal and the bytes as a received header with no line
    /// ending and no <c>Invalid response header</c> (STD-396, BL-6676).
    /// </summary>
    private async ValueTask<byte[]?> ReadStatusLineBytesReportingCutOffRefusalAsync(bool afterInterimHead, CancellationToken cancellationToken)
    {
        try
        {
            return await lines.ReadLineAsync(true, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpTransferException refusal) when (refusal.Message == HttpTransferMessages.Http09NotAllowed)
        {
            Events.ReportInfo(Http09RefusalInfo(afterInterimHead));
            refusedStatusBytes = lines.TakeRemaining();
            Events.ReportResponseHeader(refusedStatusBytes);
            throw;
        }
    }

    // After an interim head curl keeps refused bytes that begin with a CR or LF in -D and %{size_header}, and draws no
    // "Invalid response header" for a blank line (measured, BL-7403).
    private static bool BeginsAsALineEnding(byte[] bytes) => bytes is [(byte)'\r' or (byte)'\n', ..];

    private static string Http09RefusalInfo(bool afterInterimHead) =>
        afterInterimHead ? HttpTransferMessages.InvalidStatusLine : HttpTransferMessages.Http09NotAllowed;

    /// <summary>
    /// Parses a whole first line as <see cref="ParseStatusLineOrDeferCodeRefusal" /> does; when it is refused as HTTP/0.9,
    /// first writes the <c>-v</c> lines curl 8.23.0 writes: the refusal (after a 1xx head, <c>Invalid status line</c>), the
    /// line as a received header, and <c>Invalid response header</c> (STD-396, BL-6676).
    /// </summary>
    private HttpStatusLine ParseStatusLineReportingHttp09Refusal(byte[] bytes, string line, bool afterInterimHead)
    {
        try
        {
            return ParseStatusLineOrDeferCodeRefusal(bytes, line);
        }
        catch (HttpTransferException refusal) when (refusal.Message == HttpTransferMessages.Http09NotAllowed)
        {
            Events.ReportInfo(Http09RefusalInfo(afterInterimHead));
            refusedStatusBytes = bytes;
            Events.ReportResponseHeader(bytes);
            if (!(afterInterimHead && BeginsAsALineEnding(bytes)))
            {
                Events.ReportInfo(HttpTransferMessages.InvalidResponseHeader);
            }

            throw;
        }
    }

    /// <summary>
    /// Starts the head with a status line that parsed as <paramref name="statusLine" />; a NUL byte in it fails the transfer carrying
    /// that status line, so <c>%{http_code}</c> reports its code as curl 8.23.0 does (STD-351).
    /// </summary>
    /// <param name="statusLine">The status line the line parsed as.</param>
    /// <param name="line">The line.</param>
    /// <exception cref="HttpTransferException">The line holds a NUL byte (exit 8).</exception>
    private void StartHeadKeepingStatusLine(HttpStatusLine statusLine, HttpLine line)
    {
        try
        {
            builder.StartHead(line, statusLine.StatusCode);
        }
        catch (HttpTransferException refusal)
        {
            refusal.StatusLineBeforeFailure ??= statusLine;
            throw;
        }
    }

    /// <summary>
    /// Fails a status line with a carriage return in it, which parsed as <paramref name="statusLine" />, carrying
    /// that status line, so <c>%{http_code}</c> reports its code as curl 8.23.0 does (STD-314, measured, BL-6448 Notes).
    /// </summary>
    /// <param name="statusLine">The status line the line parsed as.</param>
    /// <param name="line">The line, its carriage returns kept.</param>
    /// <exception cref="HttpTransferException">The line holds a carriage return (exit 8).</exception>
    private static void RefuseCarriageReturnAfter(HttpStatusLine statusLine, HttpLine line)
    {
        try
        {
            line.RefuseCarriageReturn();
        }
        catch (HttpTransferException refusal)
        {
            refusal.StatusLineBeforeFailure = statusLine;
            throw;
        }
    }

    /// <summary>
    /// Reads header lines through the head's empty line, or until the peer closes, releasing
    /// each header's held lines once the header is whole; the empty line of a head that is not
    /// informational is held for <see cref="ReportHeldLines" /> rather than reported. In an
    /// HTTP/1.0 head, a header line that <see cref="HttpConnectionPersistence.KeepsHttp10Alive" />
    /// is preceded by <see cref="HttpConnectionInfoLines.Http10KeepAlive" />, and a Content-Length
    /// header line too large to hold by <see cref="HttpConnectionInfoLines.OverflowContentLength" />
    /// (<see cref="InfoLineBefore" />).
    /// </summary>
    /// <param name="statusLine">The head's status line.</param>
    /// <param name="cancellationToken">Cancels every read.</param>
    /// <returns><see langword="true" /> when the peer closed before the empty line.</returns>
    private async ValueTask<bool> ReadHeaderLinesAsync(HttpStatusLine statusLine, CancellationToken cancellationToken)
    {
        bool informational = IsInterim(statusLine);
        holdsWholeHeaders = !informational;
        headStatusLine = statusLine;
        readingHeaderLines = true;
        while (await lines.ReadLineAsync(false, cancellationToken).ConfigureAwait(false) is { } bytes)
        {
            HttpLine line = HttpLine.SplitHeaderLine(bytes);
            if (line.IsEmpty)
            {
                readingHeaderLines = false;
                builder.EndHead(line);
                ReleaseHeldHeader();
                heldEmptyLine = bytes;
                if (informational)
                {
                    await WriteInterimLinesAsync(statusLine, builder.HeadLengthSoFar - line.Terminator.Length, cancellationToken).ConfigureAwait(false);
                    ReportHeldLines();
                }

                return false;
            }

            bool folds = builder.FoldsIntoPendingHeader(line);
            if (IsJudgedByTheNextByte(line, folds) && await ClosesAfterHeldLineAsync(bytes, line, folds, cancellationToken).ConfigureAwait(false))
            {
                EndHeadAtHeldLine(statusLine, bytes, line, folds);
                return true;
            }

            line.RefuseCarriageReturn();
            AddLineReleasingWholeHeaderBeforeColonlessLine(line, folds);
            HoldHeaderLine(statusLine, bytes, line, folds);
            if (informational)
            {
                await WriteInterimLinesAsync(statusLine, builder.HeadLengthSoFar, cancellationToken).ConfigureAwait(false);
            }

            if (HeadersStoredBefore + informationalHeaderCount == MaximumHeaderCount)
            {
                throw TooManyHeaders();
            }
        }

        EndHeadAtClose();
        return true;
    }

    // A line curl would refuse, which it does only once the byte after it is in.
    private bool IsJudgedByTheNextByte(HttpLine line, bool folds) => IsColonlessHeader(line, folds) || builder.Refuses(line);

    // Holds the line while the next byte is awaited, so a timeout meanwhile finds it (BL-7401). A line with a colon is
    // then part of the head; a colon-less one is not.
    private async ValueTask<bool> ClosesAfterHeldLineAsync(byte[] bytes, HttpLine line, bool folds, CancellationToken cancellationToken)
    {
        bool isColonless = IsColonlessHeader(line, folds);
        lineHeld = bytes;
        heldLineIsColonless = isColonless;
        bool closes;
        try
        {
            closes = await lines.ClosesBeforeNextHeaderAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!isColonless)
        {
            builder.AddCutLine(line);
            throw;
        }

        lineHeld = null;
        return closes;
    }

    // The close came before the byte that would have judged the line: a colon-less one is dropped, any other is kept (BL-7404).
    private void EndHeadAtHeldLine(HttpStatusLine statusLine, byte[] bytes, HttpLine line, bool folds)
    {
        if (IsColonlessHeader(line, folds))
        {
            DropColonlessLastLine(bytes);
            return;
        }

        builder.AddCutLine(line);
        HoldHeaderLine(statusLine, bytes, line, folds);
        EndHeadAtClose();
    }

    private void HoldHeaderLine(HttpStatusLine statusLine, byte[] bytes, HttpLine line, bool folds)
    {
        if (!folds)
        {
            ReleaseHeldHeader();
            heldHeaderInfoLine = InfoLineBefore(statusLine, line.Content);
        }

        heldHeaderLines.Add(bytes);
    }

    private static bool IsColonlessHeader(HttpLine line, bool folds) => !folds && !line.Content.Contains(':', StringComparison.Ordinal);

    /// <summary>
    /// Drops the colon-less line the peer closed after, which curl 8.24.0 does not refuse (measured, BL-7139):
    /// with nothing after it <c>-v</c> shows it and <c>Invalid response header</c>; with an unfinished line that
    /// would have folded into it, <c>-v</c> shows it with no line ending. The header before it is still acted on.
    /// </summary>
    private void DropColonlessLastLine(byte[] bytes)
    {
        byte[] unfinishedLine = lines.TakeRemaining();
        lastHeaderShownWhole = true;
        builder.EndHeadAtClose([]);
        ReleaseHeldHeader();
        HoldColonlessCutOffLine(bytes, unfinishedLine);
    }

    // A held line with a colon is part of the head, so only -v's showing of it is left.
    private void HoldCutOffHeldLine(byte[] held, byte[] unfinishedLine)
    {
        if (heldLineIsColonless)
        {
            HoldColonlessCutOffLine(held, unfinishedLine);
            return;
        }

        cutOffLines.Add(held);
    }

    // A colon-less line with a half-read continuation after it is shown without its line ending and draws no line of its own.
    private void HoldColonlessCutOffLine(byte[] bytes, byte[] unfinishedLine)
    {
        cutOffLines.Add(unfinishedLine.Length == 0 ? bytes : bytes.AsSpan().TrimEnd("\r\n"u8).ToArray());
        cutOffInfoLine = unfinishedLine.Length == 0 ? HttpTransferMessages.InvalidResponseHeader : null;
    }

    /// <summary>
    /// Adds a header line to the builder. A line without a colon shows the header before it whole,
    /// so curl 8.22.0 acts on that header (stores its cookie) before failing with
    /// <c>Header without colon</c>; the header is released to <see cref="HeaderReceived" /> then
    /// (CGR-207, BL-3736).
    /// </summary>
    private void AddLineReleasingWholeHeaderBeforeColonlessLine(HttpLine line, bool folds)
    {
        try
        {
            builder.AddLine(line);
        }
        catch (HttpTransferException failure) when (!folds && failure.Message == HttpTransferMessages.HeaderWithoutColon)
        {
            ReleaseHeldHeader();
            throw;
        }
    }

    /// <summary>
    /// Ends a head the peer closed among its headers. The unfinished line the peer sent last,
    /// if any, shows the header before it whole, so curl 8.22.0 acts on that header
    /// (<see cref="HeadActedOn" />), and <see cref="HttpResponseHeadBuilder.EndHeadAtClose" />
    /// keeps a lone carriage return in the head as curl writes it (measured, BL-3556 Notes).
    /// </summary>
    private void EndHeadAtClose()
    {
        byte[] unfinishedLine = KeepLineCutAfterCarriageReturn(lines.TakeRemaining());
        lastHeaderShownWhole = ShowsPendingHeaderWhole(unfinishedLine);
        DropHeaderTheCloseLeftFolding(unfinishedLine);
        closeEmptiesInformationalHead = EmptiesInformationalHead(unfinishedLine);
        builder.EndHeadAtClose(unfinishedLine);
        ReleaseHeldHeader();
        if (unfinishedLine.Length > 0 && !HttpLine.IsBlank((char)unfinishedLine[0]))
        {
            cutOffLines.Add(unfinishedLine);
            cutOffInfoLine = InfoLineAfterCutLine(unfinishedLine);
        }
    }

    /// <summary>
    /// Whether a close after <paramref name="unfinishedLine" /> makes a <c>1xx</c> head an empty reply: the line is a
    /// lone carriage return, or there is none and the head holds a header.
    /// </summary>
    private bool EmptiesInformationalHead(byte[] unfinishedLine) =>
        unfinishedLine is [(byte)'\r'] || (unfinishedLine.Length == 0 && builder.HeaderCountWithPending > 0);

    /// <summary>
    /// When <paramref name="unfinishedLine" /> starts with a blank, drops the header it would have folded into, which curl 8.24.0 never takes:
    /// it is in neither <c>-D</c> nor <c>%{num_headers}</c>, and <c>-v</c> shows it with no line ending (measured,
    /// BL-7127). The header before it, shown whole by the dropped one, is still acted on.
    /// </summary>
    private void DropHeaderTheCloseLeftFolding(byte[] unfinishedLine)
    {
        if (unfinishedLine.Length == 0 || !HttpLine.IsBlank((char)unfinishedLine[0]))
        {
            return;
        }

        for (int index = 0; index < heldHeaderLines.Count; index++)
        {
            byte[] line = heldHeaderLines[index];
            cutOffLines.Add(index == heldHeaderLines.Count - 1 ? line.AsSpan().TrimEnd("\r\n"u8).ToArray() : line);
        }

        heldHeaderLines.Clear();
        heldHeaderInfoLine = null;
        lastHeaderShownWhole = true;
        builder.DropPendingHeader();
    }

    /// <summary>
    /// Finds the <c>-v</c> line curl 8.21.0 writes before a header line:
    /// <see cref="HttpConnectionInfoLines.Http10KeepAlive" /> in an HTTP/1.0 head when the line
    /// <see cref="HttpConnectionPersistence.KeepsHttp10Alive" />, and
    /// <see cref="HttpConnectionInfoLines.OverflowContentLength" /> when it is a Content-Length too
    /// large to hold (<see cref="HttpContentLength.OverflowsLine" />) in a head that may carry a
    /// body - not a 1xx, 204 or 304 - and <see cref="IgnoresContentLength" /> is not set
    /// (<c>lib/http.c</c>, measured, BL-1387).
    /// </summary>
    /// <param name="statusLine">The head's status line.</param>
    /// <param name="headerLine">The header line's text, without its line end.</param>
    /// <returns>The line, or <see langword="null" /> for none.</returns>
    private string? InfoLineBefore(HttpStatusLine statusLine, string headerLine)
    {
        if (statusLine.Version == new Version(1, 0) && HttpConnectionPersistence.KeepsHttp10Alive(headerLine))
        {
            return HttpConnectionInfoLines.Http10KeepAlive;
        }

        if (ProxyConnectionLineBefore(statusLine, headerLine) is { } proxyLine)
        {
            return proxyLine;
        }

        return ReadsOverflowingContentLength(statusLine, headerLine) ? HttpConnectionInfoLines.OverflowContentLength : null;
    }

    /// <summary>
    /// Finds the <c>-v</c> line curl 8.21.0 writes before a <c>Proxy-Connection</c> header line when
    /// <see cref="IsThroughHttpProxy" />: <see cref="HttpConnectionInfoLines.Http10ProxyKeepAlive" />
    /// in an HTTP/1.0 head naming <c>keep-alive</c>, <see cref="HttpConnectionInfoLines.Http11ProxyClose" />
    /// in an HTTP/1.1 head naming <c>close</c>, and none otherwise (<c>lib/http.c</c>, measured, BL-1430 Notes).
    /// </summary>
    private string? ProxyConnectionLineBefore(HttpStatusLine statusLine, string headerLine)
    {
        if (!IsThroughHttpProxy)
        {
            return null;
        }

        if (statusLine.Version == new Version(1, 0) && HttpConnectionPersistence.ProxyConnectionNames(headerLine, "keep-alive"))
        {
            return HttpConnectionInfoLines.Http10ProxyKeepAlive;
        }

        return statusLine.Version == new Version(1, 1) && HttpConnectionPersistence.ProxyConnectionNames(headerLine, "close")
            ? HttpConnectionInfoLines.Http11ProxyClose
            : null;
    }

    private bool ReadsOverflowingContentLength(HttpStatusLine statusLine, string headerLine) =>
        !statusLine.IsInformational
            && statusLine.StatusCode is not (204 or 304)
            && !IgnoresContentLength
            && HttpContentLength.OverflowsLine(headerLine);

    /// <summary>
    /// Releases the header the builder has just completed: in a 1xx head, tells
    /// <see cref="HeaderReceived" /> of it and reports its held lines; in the final head, holds
    /// it whole until the head ends (<see cref="FindRefusal" />). Does nothing when no header
    /// line is held.
    /// </summary>
    private void ReleaseHeldHeader()
    {
        if (heldHeaderLines.Count == 0)
        {
            return;
        }

        if (holdsWholeHeaders)
        {
            heldHeaders.Add(new HeldHeader(builder.LastHeader, [.. heldHeaderLines], heldHeaderInfoLine));
            heldHeaderLines.Clear();
            heldHeaderInfoLine = null;
            return;
        }

        informationalHeaderCount++;
        HeaderReceived(headStatusLine!, builder.LastHeader);
        ReportHeldHeaderLines();
    }

    /// <summary>
    /// Releases the final head's whole headers before its refused header, or all of them when
    /// none is refused; a refused head drops the rest and its empty line unreported. A head the
    /// peer closed among its headers with none refused releases all but its last header, which
    /// it holds unacted on for <see cref="ReportHeldLines" />: reported then, but never told to
    /// <see cref="HeaderReceived" />, so its cookie is never stored (<see cref="HeadActedOn" />;
    /// measured, BL-484 Notes), and reported after the <c>-v</c> line of a failure the head
    /// before it causes (measured, BL-485 Notes).
    /// </summary>
    private void ReleaseHeadBeforeRefusal()
    {
        if (Refusal is { } refusal)
        {
            if (refusal.ReportsRefusedHeaderLines)
            {
                heldHeaderLines.AddRange(heldHeaders[refusal.HeaderIndex].Lines);
            }

            heldHeaders.RemoveRange(refusal.HeaderIndex, heldHeaders.Count - refusal.HeaderIndex);
            heldEmptyLine = null;
            ForgetCutOffLines();
        }
        else
        {
            LeaveLastHeaderCutByCloseUnacted();
        }

        if (!LeavesFinalHeadHeld)
        {
            ReleaseActedOnHeaders();
        }
    }

    /// <summary>Marks the last header of a head the peer closed among its headers as one curl never acts on.</summary>
    private void LeaveLastHeaderCutByCloseUnacted()
    {
        if (!EndedAtEmptyLine && !lastHeaderShownWhole && heldHeaders.Count > 0)
        {
            heldHeaders[^1] = heldHeaders[^1] with { IsActedOn = false };
        }
    }

    /// <summary>
    /// Releases the held whole headers curl acts on, in the order they arrived, and keeps holding the one it does not,
    /// which is always the last.
    /// </summary>
    private void ReleaseActedOnHeaders()
    {
        while (heldHeaders is [{ IsActedOn: true } held, ..])
        {
            heldHeaders.RemoveAt(0);
            ReleaseOrDefer(held);
        }
    }

    /// <summary>
    /// Writes the final head to the header output as curl does, each header reported to <see cref="Events" /> just
    /// before its lines are written: the bytes before a header go out, then that header is released. The 1xx heads
    /// <see cref="WriteInterimHead" /> has written are left out. A write that
    /// fails therefore leaves the headers after the failed line unreported and untold to <see cref="HeaderReceived" />,
    /// and the empty line unreported unless it is the line that failed (curl 8.24.0, measured 2026-12-23, BL-7229).
    /// Headers <see cref="ReadAsync" /> did not hold (<see cref="LeavesFinalHeadHeld" />) are already reported.
    /// </summary>
    /// <param name="headBytes">The head's bytes, its interim heads first.</param>
    /// <param name="write">Writes the next of those bytes to the header output.</param>
    /// <returns>A task that completes when the head is written.</returns>
    /// <exception cref="HttpTransferException">
    /// The header output failed the write (exit 23); its <see cref="HttpTransferException.HeadBytesWrittenBeforeFailure" />
    /// is how many of <paramref name="headBytes" /> are written.
    /// </exception>
    internal async ValueTask WriteHeadReportingEachHeaderFirstAsync(ReadOnlyMemory<byte> headBytes, Func<ReadOnlyMemory<byte>, ValueTask> write)
    {
        int emptyLineStart = headBytes.Length - (heldEmptyLine?.Length ?? 0);
        try
        {
            while (heldHeaders is [{ IsActedOn: true } held, ..])
            {
                await WriteHeadUpToAsync(headBytes, held.Header.LineStart, write).ConfigureAwait(false);
                heldHeaders.RemoveAt(0);
                ReleaseOrDefer(held);
            }

            await WriteHeadUpToAsync(headBytes, emptyLineStart, write).ConfigureAwait(false);
        }
        catch (HttpTransferException)
        {
            DropHeldLines();
            throw;
        }

        // A failure here is the empty line's own, which is still held and so reported before the failure.
        await WriteHeadUpToAsync(headBytes, headBytes.Length, write).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes the heads' bytes after <see cref="HeadBytesWritten" /> up to <paramref name="end" />; a failure carries how
    /// many of <paramref name="headBytes" /> are written.
    /// </summary>
    private async ValueTask WriteHeadUpToAsync(ReadOnlyMemory<byte> headBytes, int end, Func<ReadOnlyMemory<byte>, ValueTask> write)
    {
        try
        {
            await write(headBytes[HeadBytesWritten..end]).ConfigureAwait(false);
            HeadBytesWritten = end;
        }
        catch (HttpTransferException failure)
        {
            failure.HeadBytesWrittenBeforeFailure += HeadBytesWritten;
            throw;
        }
    }

    /// <summary>Drops every held line, so none is reported.</summary>
    private void DropHeldLines()
    {
        heldHeaders.Clear();
        deferredHeaders.Clear();
        heldHeaderLines.Clear();
        heldHeaderInfoLine = null;
        heldEmptyLine = null;
    }

    /// <summary>
    /// Tells <see cref="HeaderReceived" /> of each held whole header curl acts on and reports
    /// its lines, in the order they arrived, and holds none after.
    /// </summary>
    private void ReleaseHeldHeaders()
    {
        foreach (HeldHeader held in heldHeaders)
        {
            ReleaseOrDefer(held);
        }

        heldHeaders.Clear();
    }

    /// <summary>
    /// Releases a whole header, or defers it when <see cref="DefersFrom" /> says so or one before it is deferred.
    /// </summary>
    private void ReleaseOrDefer(HeldHeader held)
    {
        if (deferredHeaders.Count > 0 || (held.IsActedOn && DefersFrom(headStatusLine!, held.Header)))
        {
            deferredHeaders.Add(held);
        }
        else
        {
            ReleaseHeader(held);
        }
    }

    /// <summary>
    /// Tells <see cref="HeaderReceived" /> of each header <see cref="DefersFrom" /> deferred
    /// that curl acts on and reports its lines, in the order they arrived, and defers none
    /// after. Does nothing when none is deferred.
    /// </summary>
    internal void ReleaseDeferredHeaders()
    {
        foreach (HeldHeader deferred in deferredHeaders)
        {
            ReleaseHeader(deferred);
        }

        deferredHeaders.Clear();
    }

    private void ReleaseHeader(HeldHeader held)
    {
        if (held.IsActedOn)
        {
            HeaderReceived(headStatusLine!, held.Header);
        }

        ReportHeaderLines(held.Lines, held.IsActedOn ? held.InfoLine : null);
    }

    /// <summary>
    /// Reports the held lines of the header not yet released, and holds none after.
    /// </summary>
    private void ReportHeldHeaderLines()
    {
        ReportHeaderLines(heldHeaderLines, heldHeaderInfoLine);
        heldHeaderInfoLine = null;
        heldHeaderLines.Clear();
    }

    /// <summary>
    /// Reports one header's lines, preceded by its info line (<see cref="InfoLineBefore" />), if any.
    /// </summary>
    private void ReportHeaderLines(IReadOnlyList<byte[]> headerLines, string? infoLine)
    {
        ReadOverflowingContentLength |= infoLine == HttpConnectionInfoLines.OverflowContentLength;
        if (infoLine is not null)
        {
            Events.ReportInfo(infoLine);
        }

        for (int first = 0; first < headerLines.Count;)
        {
            int next = first + 1;
            while (next < headerLines.Count && StartsWithBlank(headerLines[next]))
            {
                next++;
            }

            ReportFoldedHeaderLines([.. headerLines.Skip(first).Take(next - first)]);
            first = next;
        }
    }

    private static bool StartsWithBlank(byte[] line) => HttpLine.IsBlank((char)line[0]);

    /// <summary>
    /// Reports a header written over several lines. <see cref="LineReporting" /> and
    /// <see cref="LineReported" /> see each line as received, but <see cref="Events" /> gets the
    /// header as one line, each continuation's leading blanks cut to a single space, as curl
    /// 8.22.0 prints it with <c>-v</c> (<c>&lt; X-A: 1 folded</c>, BL-6626, STD-394).
    /// </summary>
    private void ReportFoldedHeaderLines(IReadOnlyList<byte[]> headerLines)
    {
        if (headerLines.Count == 1)
        {
            ReportLine(headerLines[0]);
            return;
        }

        foreach (byte[] held in headerLines)
        {
            LineReporting(held);
        }

        Events.ReportResponseHeader(Encoding.Latin1.GetBytes(UnfoldedHeaderLine(headerLines)));
        foreach (byte[] held in headerLines)
        {
            LineReported(held);
        }
    }

    private static string UnfoldedHeaderLine(IReadOnlyList<byte[]> headerLines)
    {
        StringBuilder unfolded = new();
        HttpLine last = default;
        foreach (byte[] held in headerLines)
        {
            last = HttpLine.SplitKeepingCarriageReturns(held);
            unfolded.Append(unfolded.Length == 0 ? last.Content : " " + last.Content.TrimStart(' ', '\t'));
        }

        return unfolded.Append(last.Terminator).ToString();
    }

    /// <summary>
    /// A whole header of the final head, held until the head ends.
    /// </summary>
    /// <param name="Header">The header, its continuation lines folded in.</param>
    /// <param name="Lines">Its lines as received, line ends included.</param>
    /// <param name="InfoLine">The <c>-v</c> line written before its lines, or <see langword="null" /> for none (<see cref="InfoLineBefore" />).</param>
    private sealed record HeldHeader(HttpResponseHeader Header, byte[][] Lines, string? InfoLine)
    {
        /// <summary>
        /// Gets a value indicating whether curl 8.21.0 acts on the header, so
        /// <see cref="HeaderReceived" /> is told of it: all but the last header of a head the
        /// peer closed among its headers.
        /// </summary>
        internal bool IsActedOn { get; init; } = true;
    }
}
