using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Reads an RTSP reply from the connection: the head line by line, each line written to the
/// header output (<c>-i</c>, <c>-I</c>, <c>-D</c>) once it is read, then the body, which is
/// counted and either discarded (ADR-0169) or written to the body output (BL-2789).
/// </summary>
/// <remarks>
/// Measured on curl 8.21.0 (BL-591). The status line is read as soon as it ends (curl 8.24.0, BL-7018). A header line is read only once a byte after it has
/// arrived, or when it is the blank line that ends the head: a server that closes after
/// <c>RTSP/1.0 200 OK\r\nCSeq: 1\r\n</c> leaves the <c>CSeq</c> line unread, so the reply's
/// <c>CSeq</c> is 0, while one that closes after <c>…CSeq: 1\r\nPubl</c> has sent a <c>CSeq</c>
/// of 1. A read <c>-m</c> cancels writes and counts the bytes still unread in the same way, and reports the status read so far
/// (curl 8.24.0, BL-7109). A header line followed by continuation lines (a space or tab first) is read as one line
/// with them joined, once a byte after the last has arrived (BL-840). The bytes still unread
/// when the server closes are written to the header output unchecked, continuation lines joined. Bytes before the first <c>RTSP/</c>, exactly - an interleaved <c>$</c>
/// frame or other stray bytes - are skipped unwritten (BL-1663), or each whole frame handed to the
/// transfer's interleave sink when it has one (BL-2477); a reply with no <c>RTSP/</c>
/// in it fails with 52, <c>Empty reply from server</c>, nothing written, once the server
/// closes; so does a connection closed before any byte. A head longer than <see cref="MaximumHeadLength" /> fails with 100, as the HTTP
/// library's does. A failed read fails with 56, a failed header write with 23.
/// </remarks>
internal static class RtspReplyReader
{
    /// <summary>The most bytes a reply head may take before the transfer fails with 100.</summary>
    internal const int MaximumHeadLength = 102400;

    /// <summary>The exit 52 message for a reply that is empty or not RTSP.</summary>
    internal const string EmptyReply = "Empty reply from server";

    /// <summary>The exit 100 message for a head longer than <see cref="MaximumHeadLength" />.</summary>
    internal const string HeadTooLarge = "A value or data field grew larger than allowed";

    /// <summary>The key a cancelled head read carries what was read of the head under, for the handler's report.</summary>
    internal const string StalledHeadDataKey = "Curl.Rtsp.StalledHead";

    /// <summary>The key a cancelled head read carries the bytes it still held under, spelled as <c>TransferPerformer.HeadBytesHeldAtTimeoutDataKey</c> spells it.</summary>
    private const string HeadBytesHeldAtTimeoutDataKey = "Curl.Engine.HeadBytesHeldAtTimeout";

    /// <summary>The exit 8 message for a head after an interim reply whose first line is not a status line.</summary>
    internal const string InvalidStatusLine = "Invalid status line";

    private const int SwitchingProtocolsStatusCode = 101;

    private const int BufferSize = 16384;

    /// <summary>
    /// Reads the reply head, writing each line to <paramref name="headerOutput" /> and
    /// reporting it to <paramref name="events" /> for <c>-v</c>, except the blank line that
    /// ends it, which is returned as <see cref="RtspReplyHead.EndLine" /> for the caller to
    /// report after any <c>-f</c> refusal, as curl 8.21.0 does (BL-593).
    /// </summary>
    /// <param name="connection">The connection the request was sent on.</param>
    /// <param name="session">The transfer's session state, which keeps or checks each <c>Session</c> header.</param>
    /// <param name="headerOutput">Where the head is written, or <see langword="null" /> for nowhere.</param>
    /// <param name="events">Where each head line is reported.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <param name="log">Receives each header line's name.</param>
    /// <param name="maxFileSize">The transfer's <c>--max-filesize</c> limit, handed to <see cref="RtspReplyHeadParser" />.</param>
    /// <param name="frames">
    /// Takes the interleaved frames before the reply, or <see langword="null" /> to skip them unwritten,
    /// as the curl tool, which sets up no channel, does (BL-1663, measured again on 8.22.0 in BL-2477).
    /// </param>
    /// <returns>What was read of the head.</returns>
    /// <exception cref="RtspTransferException">The reply is refused, or a read or write failed.</exception>
    internal static async ValueTask<RtspReplyHead> ReadHeadAsync(IConnection connection, RtspSessionState session, Stream? headerOutput, ITransferEvents events, CancellationToken cancellationToken, RtspTransferLog log, long? maxFileSize, RtspInterleavedFrameFilter? frames = null)
    {
        RtspReplyHead? interim = null;
        while (true)
        {
            RtspReplyHead head = await ReadOneHeadAfterAsync(interim, connection, session, headerOutput, events, cancellationToken, log, maxFileSize, frames).ConfigureAwait(false);
            int interimLength = interim?.Length ?? 0;
            if (head.EndLine is null)
            {
                return head with { Length = head.Length + interimLength };
            }

            if (head.StatusCode == SwitchingProtocolsStatusCode)
            {
                // curl does not skip a 101 as it does the other 1xx heads: it is not the reply it waits for, so the transfer
                // ends empty-handed with the 101 as its status (STD-438).
                events.ReportResponseHeader(head.EndLine);
                ReportReceived(events, head.Remaining);
                log.HeaderRead(head.EndLine);
                throw new RtspTransferException(CurlExitCode.GotNothing, EmptyReply) { StatusCode = head.StatusCode, HeaderLength = head.Length + interimLength };
            }

            if (IsFinalStatus(head.StatusCode))
            {
                return head with { Length = head.Length + interimLength };
            }

            // A 1xx interim reply is not the final one: its head is shown, then the next head is read. Its Content-Length is
            // ignored, so any body bytes it announced are read as the start of the next head (STD-430, STD-438).
            events.ReportResponseHeader(head.EndLine);
            log.HeaderRead(head.EndLine);
            interim = head with { Length = head.Length + interimLength };
            session.CarriedBytes = head.Remaining;
        }
    }

    /// <summary>
    /// Reads one head. After an interim reply, a failure carries the interim status and its head bytes (curl reports them as
    /// <c>%{response_code}</c> and <c>%{size_header}</c>, STD-438).
    /// </summary>
    private static async ValueTask<RtspReplyHead> ReadOneHeadAfterAsync(RtspReplyHead? interim, IConnection connection, RtspSessionState session, Stream? headerOutput, ITransferEvents events, CancellationToken cancellationToken, RtspTransferLog log, long? maxFileSize, RtspInterleavedFrameFilter? frames)
    {
        try
        {
            return await ReadOneHeadAsync(connection, session, headerOutput, events, cancellationToken, log, maxFileSize, frames, interim).ConfigureAwait(false);
        }
        catch (RtspTransferException failure) when (interim is not null)
        {
            RtspTransferException carried = FailureAfterInterim(failure, interim);
            if (carried.RefusedLine is { } refusedLine)
            {
                await WriteAsync(headerOutput, refusedLine, cancellationToken).ConfigureAwait(false);
            }

            throw carried;
        }
    }

    private static RtspTransferException FailureAfterInterim(RtspTransferException failure, RtspReplyHead interim)
    {
        bool statusLineRefused = failure.ExitCode == CurlExitCode.WeirdServerReply && failure.StatusCode == 0;
        RtspTransferException carried = statusLineRefused ? new(failure.ExitCode, InvalidStatusLine) { RefusedLine = failure.RefusedLine } : failure;
        carried.StatusCode = failure.StatusCode == 0 ? interim.StatusCode : failure.StatusCode;
        carried.HeaderLength = failure.HeaderLength + interim.Length;
        return carried;
    }

    private static bool IsFinalStatus(int statusCode)
        => statusCode is < 100 or > 199;

    /// <summary>Hands a line to <paramref name="parser" />; a refusal after the status line carries that status, which curl reports as the response code (STD-431), and the head bytes before the refused line, which it reports as <c>%{size_header}</c> (STD-463).</summary>
    private static void AcceptLine(RtspReplyHeadParser parser, byte[] line, int lineStart, int lineEnd, bool keepsRefusedStatusLine)
    {
        try
        {
            parser.Accept(line);
        }
        catch (RtspTransferException refusal)
        {
            refusal.StatusCode = parser.HasStatus ? parser.StatusCode : 0;
            // curl counts a refused status line in %{size_header} only when it writes it, after an interim reply (BL-7018).
            refusal.HeaderLength = parser.HasStatus ? lineStart : (keepsRefusedStatusLine ? lineEnd : 0);
            refusal.RefusedLine = keepsRefusedStatusLine && !parser.HasStatus ? line : null;
            refusal.HeaderLines = parser.HeaderLines;
            throw;
        }
    }

    private static async ValueTask<RtspReplyHead> ReadOneHeadAsync(IConnection connection, RtspSessionState session, Stream? headerOutput, ITransferEvents events, CancellationToken cancellationToken, RtspTransferLog log, long? maxFileSize, RtspInterleavedFrameFilter? frames, RtspReplyHead? interim)
    {
        bool statusLineFollowsInterim = interim is not null;
        RtspReplyHeadParser parser = new(session, maxFileSize);
        byte[] buffer = new byte[Math.Max(BufferSize, session.CarriedBytes.Length)];
        session.CarriedBytes.CopyTo(buffer, 0);
        int received = session.CarriedBytes.Length;
        session.CarriedBytes = [];
        int processed = 0;
        while (true)
        {
            received = await SkipBytesBeforeReplyAsync(parser, frames, buffer, received, statusLineFollowsInterim, cancellationToken).ConfigureAwait(false);
            int lineEnd;
            while ((lineEnd = ReadableLineEnd(parser, buffer.AsSpan(0, received), processed)) > 0)
            {
                byte[] line = RtspHeaderFolding.Unfold(buffer.AsSpan(processed, lineEnd - processed));
                AcceptLine(parser, line, processed, lineEnd, statusLineFollowsInterim);
                ReportOverflow(parser, events);
                await WriteAsync(headerOutput, line, cancellationToken).ConfigureAwait(false);
                if (parser.IsComplete)
                {
                    return Head(parser, lineEnd, line, buffer[lineEnd..received]);
                }

                events.ReportResponseHeader(line);
                log.HeaderRead(line);
                processed = lineEnd;
            }

            if (statusLineFollowsInterim && frames is null)
            {
                RefuseWhatCannotBeginStatusLine(parser, buffer.AsSpan(0, received));
            }

            buffer = MakeRoom(buffer, received, parser, processed);
            int read = await ReceiveHeadBytesAsync(connection, buffer, processed, received, parser, headerOutput, interim, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return await EndEarlyAsync(parser, headerOutput, events, buffer.AsMemory(processed, received - processed), received, statusLineFollowsInterim, cancellationToken).ConfigureAwait(false);
            }

            received += read;
        }
    }

    /// <summary>
    /// Reads more of the head after the <paramref name="received" /> bytes in <paramref name="buffer" />; a cancelled read
    /// throws an <see cref="OperationCanceledException" /> that <see cref="CarryStalledHeadAsync" /> has given what was not
    /// yet read as lines.
    /// </summary>
    private static async ValueTask<int> ReceiveHeadBytesAsync(IConnection connection, byte[] buffer, int processed, int received, RtspReplyHeadParser parser, Stream? headerOutput, RtspReplyHead? interim, CancellationToken cancellationToken)
    {
        Task<int> receiving = ReceiveAsync(connection, buffer.AsMemory(received, Math.Min(buffer.Length, MaximumHeadLength) - received), cancellationToken).AsTask();
        await ((Task)receiving).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!receiving.IsCanceled)
        {
            return await receiving.ConfigureAwait(false);
        }

        OperationCanceledException cancelled = new(cancellationToken);
        await CarryStalledHeadAsync(cancelled, parser, headerOutput, buffer.AsMemory(processed, received - processed), processed, interim).ConfigureAwait(false);
        throw cancelled;
    }

    /// <summary>
    /// After an interim reply, refuses bytes that cannot begin a status line as soon as they arrive, without waiting
    /// for their line to end, as curl 8.24.0 does (BL-7018).
    /// </summary>
    private static void RefuseWhatCannotBeginStatusLine(RtspReplyHeadParser parser, ReadOnlySpan<byte> received)
    {
        if (!parser.HasStatus && !received.IsEmpty && !RtspInterleavedFrameFilter.CouldStartReply(received))
        {
            throw new RtspTransferException(CurlExitCode.WeirdServerReply, InvalidStatusLine) { HeaderLength = received.Length, RefusedLine = received.ToArray() };
        }
    }

    /// <summary>
    /// Reads the body: up to <paramref name="contentLength" /> bytes, starting with those already
    /// received after the head, or fewer when the server closes first, which curl 8.21.0 does not
    /// treat as an error (measured, BL-591). Each piece is written to <paramref name="bodyOutput" />,
    /// or discarded when it is <see langword="null" /> (BL-2789).
    /// </summary>
    /// <param name="connection">The connection the reply arrives on.</param>
    /// <param name="alreadyReceived">The bytes received after the head.</param>
    /// <param name="contentLength">The reply's <c>Content-Length</c>.</param>
    /// <param name="bodyOutput">Where the body is written, or <see langword="null" /> to discard it.</param>
    /// <param name="progress">Where the running count is reported.</param>
    /// <param name="events">Where each piece of the body is reported as received data, for <c>-v</c> and <c>--trace</c>.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <param name="reportsData"><see langword="false" /> to read the body without reporting it as received data (a <c>401</c>'s ignored body).</param>
    /// <returns>How many body bytes were read.</returns>
    /// <exception cref="RtspTransferException">A read failed (56), or a write to <paramref name="bodyOutput" /> (23).</exception>
    internal static async ValueTask<long> ReadBodyAsync(
        IConnection connection,
        byte[] alreadyReceived,
        long contentLength,
        Stream? bodyOutput,
        ITransferProgress progress,
        ITransferEvents events,
        CancellationToken cancellationToken,
        bool reportsData = true)
    {
        ITransferEvents? dataEvents = reportsData ? events : null;
        long bodyRead = Math.Min(alreadyReceived.Length, contentLength);
        ReportReceived(dataEvents, alreadyReceived.AsSpan(0, (int)bodyRead));
        await WriteAsync(bodyOutput, alreadyReceived.AsMemory(0, (int)bodyRead), cancellationToken).ConfigureAwait(false);
        byte[] buffer = new byte[BufferSize];
        int read = 1;
        while (bodyRead < contentLength && read > 0)
        {
            progress.ReportDownloaded(bodyRead, contentLength);
            read = await ReceiveAsync(connection, buffer.AsMemory(0, (int)Math.Min(buffer.Length, contentLength - bodyRead)), cancellationToken).ConfigureAwait(false);
            ReportReceived(dataEvents, buffer.AsSpan(0, read));
            await WriteAsync(bodyOutput, buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            bodyRead += read;
        }

        progress.ReportDownloaded(bodyRead, contentLength);
        return bodyRead;
    }

    /// <summary>
    /// Reports <c>Overflow Content-Length: value</c> before a <c>Content-Length</c> line whose
    /// number is too large for 64 bits, as curl 8.21.0 does (measured, BL-1403).
    /// </summary>
    private static void ReportOverflow(RtspReplyHeadParser parser, ITransferEvents events)
    {
        if (parser.LineOverflowedContentLength)
        {
            events.ReportInfo(RtspReplyHeadParser.OverflowContentLength);
        }
    }

    private static void ReportReceived(ITransferEvents? events, ReadOnlySpan<byte> bytes)
    {
        if (events is not null && !bytes.IsEmpty)
        {
            events.ReportDataReceived(bytes);
        }
    }

    /// <summary>
    /// Drops the bytes received before the reply, until no status line has been read: everything
    /// before the first <c>R</c> that can begin <c>RTSP/</c>, so an interleaved <c>$</c> frame
    /// or other stray bytes are skipped unwritten, as curl 8.21.0's <c>rtsp_filter_rtp</c> skips
    /// them on a transfer with no interleaved channel set up (measured, BL-1663).
    /// </summary>
    /// <remarks>
    /// With <paramref name="frames" />, each whole <c>$</c> frame is handed to it instead, and one
    /// not yet whole stays in <paramref name="buffer" /> to be joined with the next read (BL-2477).
    /// </remarks>
    /// <returns>How many bytes are left in <paramref name="buffer" />, from its start.</returns>
    private static async ValueTask<int> SkipBytesBeforeReplyAsync(RtspReplyHeadParser parser, RtspInterleavedFrameFilter? frames, byte[] buffer, int received, bool statusLineFollowsInterim, CancellationToken cancellationToken)
    {
        if (parser.HasStatus || (statusLineFollowsInterim && frames is null))
        {
            return received;
        }

        int start = frames is null
            ? ReplyStart(buffer.AsSpan(0, received))
            : await frames.ConsumeAsync(buffer.AsMemory(0, received), stopAtReply: true, cancellationToken).ConfigureAwait(false);
        buffer.AsSpan(start, received - start).CopyTo(buffer);
        return received - start;
    }

    /// <summary>
    /// Finds the first offset whose bytes match <c>RTSP/</c> as far as they go, or the length of
    /// <paramref name="received" /> when none does.
    /// </summary>
    private static int ReplyStart(ReadOnlySpan<byte> received)
    {
        int start = 0;
        while (start < received.Length && !RtspInterleavedFrameFilter.CouldStartReply(received[start..]))
        {
            start++;
        }

        return start;
    }

    /// <summary>
    /// Reads interleaved frames, handing each whole one to <paramref name="frames" /> and skipping
    /// every other byte, as an RTSP <c>RECEIVE</c> does in curl 8.22.0, which sends no request and
    /// expects no reply (BL-2477). Like <c>rtsp_rtp_write_resp</c>, it takes one read and stops there
    /// unless a frame is left incomplete, which it reads on to finish (BL-2787); it also stops when
    /// the server closes, dropping a frame the close cut off.
    /// </summary>
    /// <param name="connection">The transfer's connection.</param>
    /// <param name="frames">Takes each frame.</param>
    /// <param name="carried">The bytes an earlier reply left unread on the connection, read before the first read.</param>
    /// <param name="cancellationToken">Cancels the reads.</param>
    /// <exception cref="RtspTransferException">A read failed (56), or the sink took too few bytes (23).</exception>
    internal static async ValueTask ReceiveFramesAsync(IConnection connection, RtspInterleavedFrameFilter frames, byte[] carried, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[RtspInterleavedFrameFilter.MaximumFrameLength + carried.Length];
        carried.CopyTo(buffer, 0);
        int held = carried.Length;
        int read;
        do
        {
            read = await ReceiveAsync(connection, buffer.AsMemory(held), cancellationToken).ConfigureAwait(false);
            held += read;
            int consumed = await frames.ConsumeAsync(buffer.AsMemory(0, held), stopAtReply: false, cancellationToken).ConfigureAwait(false);
            buffer.AsSpan(consumed, held - consumed).CopyTo(buffer);
            held -= consumed;
        }
        while (read > 0 && held > 0);
    }

    /// <summary>
    /// Finds the end of the next line that can be read: the status line or the blank line that ends the head, or a
    /// header line a byte has arrived after that does not begin a continuation line. A header line's
    /// continuation lines are part of it, so it ends where its last continuation line ends.
    /// </summary>
    /// <returns>The offset just past the line's last line feed, or 0 when no line can be read yet.</returns>
    private static int ReadableLineEnd(RtspReplyHeadParser parser, ReadOnlySpan<byte> received, int processed)
    {
        int lineEnd = LineEnd(received, processed);
        if (!parser.HasStatus || (lineEnd > 0 && IsBlankLine(received[processed..lineEnd])))
        {
            return lineEnd;
        }

        lineEnd = EndOfContinuations(received, lineEnd);
        return lineEnd < received.Length ? lineEnd : 0;
    }

    /// <summary>
    /// Follows a header line's continuation lines, each starting with a space or a tab, to the
    /// end of the last one received whole.
    /// </summary>
    /// <param name="received">The bytes received so far.</param>
    /// <param name="lineEnd">The end of the header line, or 0 when it has not been received whole.</param>
    /// <returns>The end of the last continuation line, or 0 when one has not been received whole.</returns>
    private static int EndOfContinuations(ReadOnlySpan<byte> received, int lineEnd)
    {
        while (lineEnd > 0 && lineEnd < received.Length && RtspHeaderFolding.IsBlank(received[lineEnd]))
        {
            lineEnd = LineEnd(received, lineEnd);
        }

        return lineEnd;
    }

    /// <summary>Finds the end of the line that starts at <paramref name="start" />.</summary>
    /// <returns>The offset just past the first line feed at or after <paramref name="start" />, or 0 when there is none.</returns>
    private static int LineEnd(ReadOnlySpan<byte> received, int start)
    {
        int lineFeed = received[start..].IndexOf((byte)'\n');
        return lineFeed < 0 ? 0 : start + lineFeed + 1;
    }

    /// <summary>Determines whether <paramref name="line" /> is the blank line that ends the head.</summary>
    private static bool IsBlankLine(ReadOnlySpan<byte> line) =>
        line.Length == 1 || (line.Length == 2 && line[0] == '\r');

    /// <summary>
    /// Ends a head <c>-m</c> or the low-speed limit cut off, as curl 8.24.0 does (BL-7109): the unread bytes that can
    /// belong to the reply are written to the header output, as <see cref="EndEarlyAsync" /> writes them, and carried on
    /// <paramref name="cancelled" /> for the engine to report after the timeout's text; what was read of the head, with
    /// the interim reply's status and bytes where this head has none, is carried for the handler's report.
    /// </summary>
    private static async ValueTask CarryStalledHeadAsync(
        OperationCanceledException cancelled,
        RtspReplyHeadParser parser,
        Stream? headerOutput,
        ReadOnlyMemory<byte> unread,
        int processed,
        RtspReplyHead? interim)
    {
        ReadOnlyMemory<byte> held = BelongsToReply(parser, unread.Span) ? unread : default;
        byte[] lines = WrittenForm(parser, held.Span);

        // The transfer's token is already cancelled; curl still writes what it holds.
        await WriteAsync(headerOutput, lines, CancellationToken.None).ConfigureAwait(false);
        int statusCode = parser.HasStatus ? parser.StatusCode : interim?.StatusCode ?? 0;
        cancelled.Data[HeadBytesHeldAtTimeoutDataKey] = lines;
        cancelled.Data[StalledHeadDataKey] = new RtspReplyHead(statusCode, parser.SequenceNumber, parser.ContentLength, processed + lines.Length + (interim?.Length ?? 0), null, []) { HeaderLines = WithHeldLine(parser, lines) };
    }

    // The header lines of a cut-off head: those read, and the held one when it is whole, which only a next byte
    // would have made readable; curl 8.24.0 counts it in %{num_headers} (BL-7140).
    private static IReadOnlyList<KeyValuePair<string, string>> WithHeldLine(RtspReplyHeadParser parser, byte[] held)
    {
        int colon = Array.IndexOf(held, (byte)':');
        return parser.HasStatus && held is [.., (byte)'\n'] && colon >= 0
            ? [.. parser.HeaderLines, new(Encoding.Latin1.GetString(held, 0, colon), Encoding.Latin1.GetString(held, colon + 1, held.Length - colon - 1).Trim())]
            : parser.HeaderLines;
    }

    /// <summary>Determines whether unread bytes are part of the reply: any after its status line, else only what can begin <c>RTSP/</c>.</summary>
    private static bool BelongsToReply(RtspReplyHeadParser parser, ReadOnlySpan<byte> unread) =>
        parser.HasStatus || (!unread.IsEmpty && RtspInterleavedFrameFilter.CouldStartReply(unread));

    /// <summary>Gives unread bytes as curl writes them: a header line's continuation lines joined to it, a status line as it is.</summary>
    private static byte[] WrittenForm(RtspReplyHeadParser parser, ReadOnlySpan<byte> unread) =>
        parser.HasStatus ? RtspHeaderFolding.Unfold(unread) : unread.ToArray();

    /// <summary>
    /// Ends a head the server closed before its blank line: 52 when nothing, or nothing that can
    /// begin <c>RTSP/</c>, arrived; otherwise the unread bytes are written, a header line's
    /// continuation lines joined to it (measured, BL-840) but nothing else changed or checked.
    /// The head is then returned incomplete, with status 0 when no status line ended, except after
    /// an interim reply, where no status line is 52 (curl 8.24.0, BL-7109). The unread bytes are
    /// reported as one head line, as curl 8.21.0's <c>-v</c> writes them.
    /// </summary>
    private static async ValueTask<RtspReplyHead> EndEarlyAsync(
        RtspReplyHeadParser parser,
        Stream? headerOutput,
        ITransferEvents events,
        ReadOnlyMemory<byte> unread,
        int received,
        bool followsInterim,
        CancellationToken cancellationToken)
    {
        if (!BelongsToReply(parser, unread.Span))
        {
            throw new RtspTransferException(CurlExitCode.GotNothing, EmptyReply);
        }

        byte[] lines = WrittenForm(parser, unread.Span);
        await WriteAsync(headerOutput, lines, cancellationToken).ConfigureAwait(false);
        if (lines.Length > 0)
        {
            events.ReportResponseHeader(lines);
        }

        if (followsInterim && !parser.HasStatus)
        {
            throw new RtspTransferException(CurlExitCode.GotNothing, EmptyReply) { HeaderLength = received };
        }

        return Head(parser, received, endLine: null, []);
    }

    private static RtspReplyHead Head(RtspReplyHeadParser parser, int length, byte[]? endLine, byte[] remaining) =>
        new(parser.StatusCode, parser.SequenceNumber, parser.ContentLength, length, endLine, remaining) { Challenges = parser.Challenges, HeaderLines = parser.HeaderLines, IsChunked = parser.IsChunked };

    private static byte[] MakeRoom(byte[] buffer, int received, RtspReplyHeadParser parser, int processed)
    {
        if (received >= MaximumHeadLength)
        {
            throw new RtspTransferException(CurlExitCode.TooLarge, HeadTooLarge)
            {
                StatusCode = parser.HasStatus ? parser.StatusCode : 0,
                HeaderLength = processed,
                HeaderLines = parser.HeaderLines,
            };
        }

        if (received < buffer.Length)
        {
            return buffer;
        }

        Array.Resize(ref buffer, buffer.Length * 2);
        return buffer;
    }

    private static async ValueTask<int> ReceiveAsync(IConnection connection, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        try
        {
            return await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            throw RtspIoFailures.ReceiveFailed(exception);
        }
    }

    private static async ValueTask WriteAsync(Stream? headerOutput, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        if (headerOutput is null || bytes.IsEmpty)
        {
            return;
        }

        try
        {
            await headerOutput.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            throw RtspIoFailures.WriteFailed(bytes.Length, exception);
        }
    }
}
