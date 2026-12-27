using System.Globalization;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Reads the reply to an upgrade request from the connection up to the blank line that ends
/// its head, keeping any bytes that arrived after it for the frame reader (ADR-0128).
/// </summary>
/// <remarks>
/// Lines may end in CRLF or a bare LF. A connection closed before a status line is whole fails with 52,
/// <c>Empty reply from server</c>; after one, the close ends the head
/// (<see cref="EndHeadCutByClose" />, measured against curl 8.24.0, BL-7127). Bytes
/// that cannot begin <c>HTTP/</c> fail as soon as they arrive, with 1 as the first head and with
/// 8, <c>Invalid status line</c>, after an interim one (STD-540). Each status line is judged, and
/// each line kept in <see cref="WsReceivedReplyHeads" />, as soon as it is whole, so a failure or
/// <c>-m</c> later in the reply leaves the lines curl has read by then. The limits are curl 8.24.0's on any HTTP reply (STD-538), as the HTTP library's: a line of
/// <see cref="MaximumLineLength" /> bytes or more, its line ending included, fails with 100, and
/// heads totalling more than <see cref="MaximumHeadsLength" /> bytes, interim ones included, with
/// 56. A failed read fails with 56 (<see cref="WsIoFailures" />).
/// </remarks>
internal static class WsUpgradeResponseReader
{
    /// <summary>A reply line of this many bytes, its line ending included, or more fails with 100.</summary>
    internal const int MaximumLineLength = 102400;

    /// <summary>The most bytes all the reply's heads may total before the transfer fails with 56.</summary>
    internal const int MaximumHeadsLength = 307200;

    /// <summary>
    /// The exit 52 message for a connection that closed before a head arrived, or, after a
    /// <c>101</c>, before any frame byte did.
    /// </summary>
    internal const string EmptyReply = "Empty reply from server";

    private const string LineTooLarge = "A value or data field grew larger than allowed";

    private const string InvalidStatusLine = "Invalid status line";

    private const int InitialBufferSize = 16384;

    /// <summary>Reads the reply head.</summary>
    /// <param name="connection">The connection the upgrade request was sent on.</param>
    /// <param name="received">Takes each reply line as it is read, so the caller has them when the read fails or is cancelled.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The status code, the head and the bytes that followed it.</returns>
    /// <exception cref="WsTransferException">The reply ended early or curl refuses it.</exception>
    internal static async ValueTask<WsUpgradeResponse> ReadAsync(IConnection connection, WsReceivedReplyHeads received, CancellationToken cancellationToken)
    {
        byte[] pending = [];
        while (true)
        {
            int headStart = received.Length;
            WsUpgradeResponse head = await ReadHeadAsync(connection, pending, received, cancellationToken).ConfigureAwait(false);
            if (head.IsCutByClose || !IsInterim(head.StatusCode))
            {
                RefuseCodeBelow100(head, headStart, received);
                return head with { InterimHeads = received.BytesBefore(headStart) };
            }

            RefuseRefusedLine(headStart, received);
            pending = head.Remaining;
        }
    }

    /// <summary>
    /// Whether a head of this status is skipped: curl 8.24.0 reads on past any <c>1xx</c> head but
    /// <c>101</c> to the head that follows it (measured with <c>103</c> and <c>100</c>, BL-6895).
    /// </summary>
    private static bool IsInterim(int statusCode) => IsInformational(statusCode) && statusCode != 101;

    /// <summary>
    /// Refuses a whole head whose status code is below 100 once all of it is read, as curl 8.24.0 does (measured,
    /// BL-7128): a header line it refuses is reported first, and a head cut by the close is not refused at all.
    /// </summary>
    private static void RefuseCodeBelow100(WsUpgradeResponse head, int headStart, WsReceivedReplyHeads received)
    {
        if (head.IsCutByClose || head.StatusCode >= 100)
        {
            return;
        }

        RefuseRefusedLine(headStart, received);
        throw new WsTransferException(CurlExitCode.UnsupportedProtocol, WsStatusLine.UnsupportedResponseCode);
    }

    /// <summary>
    /// Reads one head, starting from the bytes <paramref name="pending" /> that followed the one before it, adding
    /// each of its lines to <paramref name="heads" />.
    /// </summary>
    private static async ValueTask<WsUpgradeResponse> ReadHeadAsync(IConnection connection, byte[] pending, WsReceivedReplyHeads heads, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[Math.Max(InitialBufferSize, pending.Length)];
        pending.CopyTo(buffer, 0);
        int received = pending.Length;
        int lineStart = 0;
        int headStart = heads.Length;
        bool afterInterimHead = headStart > 0;
        RefuseWhatCannotBeginAStatusLine(buffer.AsSpan(0, received), afterInterimHead);
        while (true)
        {
            int headLength = FindHeadEnd(buffer.AsSpan(0, received), ref lineStart, heads);
            if (headLength > 0)
            {
                return new WsUpgradeResponse(heads.StatusCode, buffer[..headLength], buffer[headLength..received]);
            }

            if (received == buffer.Length)
            {
                Array.Resize(ref buffer, buffer.Length * 2);
            }

            heads.Unkept = buffer.AsMemory(lineStart, received - lineStart);
            if (IsRefusedBeforeTheNextRead(heads))
            {
                return new WsUpgradeResponse(heads.StatusCode, heads.LastHead, buffer[lineStart..received]);
            }

            int read = await ReceiveAsync(connection, buffer.AsMemory(received), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return EndHeadCutByClose(KeepHeldLine(buffer.AsSpan(lineStart, received - lineStart), heads), headStart, heads);
            }

            received += read;
            if (lineStart == 0)
            {
                RefuseWhatCannotBeginAStatusLine(buffer.AsSpan(0, received), afterInterimHead);
            }
        }
    }

    // curl refuses a line as soon as a byte of the next one, not a blank, shows it whole (BL-7447).
    private static bool IsRefusedBeforeTheNextRead(WsReceivedReplyHeads heads) =>
        !heads.Unkept.IsEmpty && !IsBlankStart(heads.Unkept.Span) && heads.HasHeaderLine && heads.RefusesHead(heads.StatusCode, heads.LastHead);

    // Keeps the whole colon-less line unkept begins with, held until the close showed nothing continues it, and gives
    // what never ended after it.
    private static ReadOnlySpan<byte> KeepHeldLine(ReadOnlySpan<byte> unkept, WsReceivedReplyHeads heads)
    {
        int length = unkept.IndexOf((byte)'\n') + 1;
        heads.Add(unkept[..length]);
        return unkept[length..];
    }

    /// <summary>
    /// Tells whether <paramref name="cutLine" /> is a status line cut after its carriage return, which curl 8.24.0
    /// answers with <c>Invalid response header</c> (measured, BL-7402).
    /// </summary>
    internal static bool IsStatusLineCutAfterCarriageReturn(ReadOnlySpan<byte> cutLine) =>
        cutLine.StartsWith("HTTP/"u8) && cutLine[^1] == (byte)'\r';

    // The close came before a whole status line: one cut after its carriage return is not curl's empty reply.
    private static WsTransferException EndedInStatusLine(ReadOnlySpan<byte> cutLine) =>
        new(CurlExitCode.GotNothing, IsStatusLineCutAfterCarriageReturn(cutLine) ? WsInfoLines.InvalidResponseHeader : EmptyReply)
        {
            CutStatusLine = cutLine.ToArray(),
        };

    /// <summary>
    /// Ends a head the peer closed before its empty line, as curl 8.24.0 does (measured, BL-7127). With no whole
    /// status line it is an empty reply. A lone carriage return stays in the head. An unfinished line starting with a
    /// blank drops the header it would have folded into; with no unfinished line, a last header line curl refuses is
    /// dropped unrefused, since no byte showed it whole. A <c>1xx</c> head, <c>101</c> included, is then an empty
    /// reply when the lone carriage return ended it, or when it holds a header and the close fell between lines; any
    /// other head is complete.
    /// </summary>
    /// <param name="unfinishedLine">The bytes after the last whole line.</param>
    /// <param name="headStart">Where this head starts in <paramref name="heads" />.</param>
    /// <param name="heads">The lines of the reply read so far.</param>
    /// <returns>The head, marked as cut by the close.</returns>
    /// <exception cref="WsTransferException">The reply is empty (exit 52) or a whole header line is refused (exit 8).</exception>
    private static WsUpgradeResponse EndHeadCutByClose(ReadOnlySpan<byte> unfinishedLine, int headStart, WsReceivedReplyHeads heads)
    {
        if (heads.Length == headStart)
        {
            throw EndedInStatusLine(unfinishedLine);
        }

        if (heads.TryAddHeaderCutAfterCarriageReturn(unfinishedLine, out int cutHeaderStart))
        {
            return EndHeadAtHeaderCutAfterCarriageReturn(headStart, cutHeaderStart, heads);
        }

        return EndHeadCutBetweenHeaderLines(unfinishedLine, headStart, heads);
    }

    private static WsUpgradeResponse EndHeadCutBetweenHeaderLines(ReadOnlySpan<byte> unfinishedLine, int headStart, WsReceivedReplyHeads heads)
    {
        byte[] droppedLine = DropHeaderNeverShownWhole(unfinishedLine, headStart, heads);
        int actedLength = ActedLength(unfinishedLine, droppedLine, headStart, heads);
        bool colonlessLineDropped = IsColonless(droppedLine);
        bool emptiesInformationalHead = !colonlessLineDropped && EmptiesInformationalHead(unfinishedLine, heads);
        if (unfinishedLine is [(byte)'\r'])
        {
            heads.Add(unfinishedLine);
        }

        if (IsInformational(heads.StatusCode) && emptiesInformationalHead)
        {
            throw new WsTransferException(CurlExitCode.GotNothing, EmptyReply);
        }

        bool isInvalid = unfinishedLine.IsEmpty ? colonlessLineDropped : IsCutAfterCarriageReturn(unfinishedLine);
        return CutHead(heads, CutOffLineOf(unfinishedLine, droppedLine), isInvalid, actedLength);
    }

    // The last line of a head nothing followed is one curl never acts on (BL-7447).
    private static int ActedLength(ReadOnlySpan<byte> unfinishedLine, byte[] droppedLine, int headStart, WsReceivedReplyHeads heads) =>
        (unfinishedLine.IsEmpty && droppedLine.Length == 0 ? heads.LastHeaderLineStart : heads.Length) - headStart;
    // The lines before the cut one are all shown whole by it, so curl refuses any of them it would refuse.
    private static WsUpgradeResponse EndHeadAtHeaderCutAfterCarriageReturn(int headStart, int cutHeaderStart, WsReceivedReplyHeads heads)
    {
        int actedLength = cutHeaderStart - headStart;
        RefuseRefusedLine(headStart, heads, heads.LastHead[..actedLength]);
        if (IsInformational(heads.StatusCode))
        {
            throw new WsTransferException(CurlExitCode.GotNothing, EmptyReply);
        }

        return CutHead(heads, [], false, actedLength);
    }

    // A colon-less line cut after its carriage return is curl's "Invalid response header" (BL-7443).
    private static bool IsCutAfterCarriageReturn(ReadOnlySpan<byte> line) => line.Length > 1 && line[^1] == (byte)'\r' && !IsBlankStart(line);

    private static WsUpgradeResponse CutHead(WsReceivedReplyHeads heads, byte[] cutOffLine, bool cutOffLineIsInvalid, int actedLength) =>
        new(heads.StatusCode, heads.LastHead, []) { IsCutByClose = true, CutOffLine = cutOffLine, CutOffLineIsInvalid = cutOffLineIsInvalid, ActedHeadLength = actedLength };

    private static bool IsColonless(byte[] droppedLine) => droppedLine.Length > 0 && !droppedLine.Contains((byte)':');

    /// <summary>
    /// What <c>-v</c> shows besides the head (measured, BL-7139): the dropped header, whole when nothing followed it
    /// and without its line ending when an unfinished line folded into it; else the unfinished line, unless it is the
    /// lone carriage return already in the head.
    /// </summary>
    private static byte[] CutOffLineOf(ReadOnlySpan<byte> unfinishedLine, byte[] droppedLine)
    {
        if (droppedLine.Length == 0)
        {
            return unfinishedLine is [(byte)'\r'] ? [] : unfinishedLine.ToArray();
        }

        return unfinishedLine.IsEmpty ? droppedLine : droppedLine.AsSpan().TrimEnd("\r\n"u8).ToArray();
    }

    private static bool IsInformational(int statusCode) => statusCode / 100 == 1;

    /// <summary>
    /// Whether a close after <paramref name="unfinishedLine" /> makes a <c>1xx</c> head an empty reply: the line is a
    /// lone carriage return, or there is none and the head holds a header.
    /// </summary>
    private static bool EmptiesInformationalHead(ReadOnlySpan<byte> unfinishedLine, WsReceivedReplyHeads heads) =>
        unfinishedLine is [(byte)'\r'] || (unfinishedLine.IsEmpty && heads.LastHead.AsSpan().Count((byte)'\n') > 1);

    /// <summary>
    /// Cuts from <paramref name="heads" /> the header line of a head cut by the close that curl never takes, and
    /// refuses any other line it would have refused (<see cref="WsHeaderLines" />).
    /// </summary>
    private static byte[] DropHeaderNeverShownWhole(ReadOnlySpan<byte> unfinishedLine, int headStart, WsReceivedReplyHeads heads)
    {
        byte[] head = heads.LastHead;
        int lastLineStart = head.AsSpan(0, head.Length - 1).LastIndexOf((byte)'\n') + 1;
        byte[] droppedLine = [];
        if (lastLineStart > 0 && IsNeverShownWhole(unfinishedLine, head, lastLineStart))
        {
            droppedLine = head[lastLineStart..];
            heads.CutTo(headStart + lastLineStart);
        }

        // curl judges a line by the byte after it, so a last line the close followed is kept unjudged (BL-7404).
        bool lastLineIsUnjudged = unfinishedLine.IsEmpty && droppedLine.Length == 0 && lastLineStart > 0;
        RefuseRefusedLine(headStart, heads, lastLineIsUnjudged ? head[..lastLineStart] : heads.LastHead);
        return droppedLine;
    }

    /// <summary>
    /// Whether the head's last header line is one curl never takes: <paramref name="unfinishedLine" /> would have
    /// folded into it, or nothing followed it and curl would refuse it.
    /// </summary>
    private static bool IsNeverShownWhole(ReadOnlySpan<byte> unfinishedLine, byte[] head, int lastLineStart) =>
        unfinishedLine.IsEmpty
            ? WsHeaderLines.FindRefusedLine(head, out _) == lastLineStart && !head.AsSpan(lastLineStart).Contains((byte)':')
            : unfinishedLine[0] is (byte)' ' or (byte)'\t';

    /// <summary>Refuses the first header line of the head from <paramref name="headStart" /> that curl refuses, keeping the lines before it.</summary>
    private static void RefuseRefusedLine(int headStart, WsReceivedReplyHeads heads) => RefuseRefusedLine(headStart, heads, heads.LastHead);

    private static void RefuseRefusedLine(int headStart, WsReceivedReplyHeads heads, byte[] judged)
    {
        int acceptedLength = WsHeaderLines.FindRefusedLine(judged, out string? refusal);
        if (refusal is not null)
        {
            heads.CutTo(headStart + acceptedLength);
            throw new WsTransferException(CurlExitCode.WeirdServerReply, refusal);
        }
    }

    /// <summary>
    /// Finds the end of the head: the first empty line after the status line. Complete lines
    /// already scanned are skipped by advancing <paramref name="lineStart" />; each new one is held to the limits and
    /// added to <paramref name="heads" />.
    /// </summary>
    /// <param name="received">The bytes received so far.</param>
    /// <param name="lineStart">Where the first line not yet scanned starts.</param>
    /// <param name="heads">The lines of the reply read so far, the interim heads' included.</param>
    /// <returns>The length of the head, blank line included, or 0 while it has not ended.</returns>
    /// <exception cref="WsTransferException">A line or the heads are too long, or the status line is refused.</exception>
    private static int FindHeadEnd(ReadOnlySpan<byte> received, ref int lineStart, WsReceivedReplyHeads heads)
    {
        while (true)
        {
            int lineLength = WholeLineLength(received[lineStart..]);
            if (lineLength == 0)
            {
                return 0;
            }

            ReadOnlySpan<byte> line = received.Slice(lineStart, lineLength);
            LineRead read = ReadLineKind(received, lineStart, lineLength, heads);
            if (read == LineRead.Held)
            {
                return 0;
            }

            KeepLine(line, lineStart, heads);
            lineStart += lineLength;
            HoldHeadsToLimit(heads.Length);
            if (read == LineRead.EndsHead)
            {
                return lineStart;
            }
        }
    }

    // The length of the line bytes begin with, its line feed included; 0 while it has none.
    private static int WholeLineLength(ReadOnlySpan<byte> bytes)
    {
        int lineFeed = bytes.IndexOf((byte)'\n');
        int length = lineFeed < 0 ? bytes.Length : lineFeed + 1;
        if (length >= MaximumLineLength)
        {
            throw new WsTransferException(CurlExitCode.TooLarge, LineTooLarge);
        }

        return lineFeed < 0 ? 0 : length;
    }

    private static void KeepLine(ReadOnlySpan<byte> line, int lineStart, WsReceivedReplyHeads heads)
    {
        if (lineStart == 0)
        {
            heads.StartHead(Encoding.Latin1.GetString(line[..^1]).TrimEnd('\r'));
        }

        heads.Add(line);
    }

    /// <summary>
    /// Tells what a whole line does. The blank line after the status line ends the head. A colon-less header line is
    /// held until the bytes after it show whether it is continued, and ends the head as
    /// soon as they show it is not, so it is refused at once, as curl 8.24.0 does (measured, BL-7401). A line that
    /// continues a header is not colon-less, and a NUL draws its own refusal.
    /// </summary>
    /// <param name="received">The bytes of the head received so far.</param>
    /// <param name="lineStart">Where the line starts; 0 for the status line.</param>
    /// <param name="lineLength">The line's length, its line feed included.</param>
    /// <param name="heads">The lines kept so far.</param>
    /// <returns>Whether the line is held, ends the head, or is kept as any other.</returns>
    private static LineRead ReadLineKind(ReadOnlySpan<byte> received, int lineStart, int lineLength, WsReceivedReplyHeads heads)
    {
        if (IsBlankLineAfterTheStatusLine(received, lineStart, lineLength - 1))
        {
            return LineRead.EndsHead;
        }

        ReadOnlySpan<byte> line = received.Slice(lineStart, lineLength);
        if (lineStart == 0 || !IsColonlessHeader(line, heads))
        {
            return LineRead.Kept;
        }

        return ReadAfterColonlessLine(received[(lineStart + lineLength)..]);
    }

    private static LineRead ReadAfterColonlessLine(ReadOnlySpan<byte> following)
    {
        if (following.IsEmpty)
        {
            return LineRead.Held;
        }

        if (!IsBlankStart(following))
        {
            return LineRead.EndsHead;
        }

        if (following.Length >= MaximumLineLength)
        {
            throw new WsTransferException(CurlExitCode.TooLarge, LineTooLarge);
        }

        return following.Contains((byte)'\n') ? LineRead.Kept : LineRead.Held;
    }

    private static bool IsColonlessHeader(ReadOnlySpan<byte> line, WsReceivedReplyHeads heads) =>
        !line.Contains((byte)':') && !(IsBlankStart(line) && heads.HasHeaderLine);

    /// <summary>Tells whether <paramref name="bytes" /> begin with a blank, as a continuation line does.</summary>
    internal static bool IsBlankStart(ReadOnlySpan<byte> bytes) => bytes[0] is (byte)' ' or (byte)'\t';

    private enum LineRead
    {
        Kept,
        Held,
        EndsHead,
    }

    private static bool IsBlankLineAfterTheStatusLine(ReadOnlySpan<byte> received, int lineStart, int lineFeed) =>
        lineStart > 0 && (lineFeed == 0 || (lineFeed == 1 && received[lineStart] == '\r'));

    private static void HoldHeadsToLimit(int total)
    {
        if (total > MaximumHeadsLength)
        {
            string message = string.Create(CultureInfo.InvariantCulture, $"Too large response headers: {total} > {MaximumHeadsLength}");
            throw new WsTransferException(CurlExitCode.RecvError, message);
        }
    }

    private static void RefuseWhatCannotBeginAStatusLine(ReadOnlySpan<byte> received, bool afterInterimHead)
    {
        if (!WsStatusLine.CanBegin(received))
        {
            int lineFeed = received.IndexOf((byte)'\n');
            throw afterInterimHead
                ? new WsTransferException(CurlExitCode.WeirdServerReply, InvalidStatusLine) { RefusedStatusLine = received[..(lineFeed < 0 ? received.Length : lineFeed + 1)].ToArray() }
                : new WsTransferException(CurlExitCode.UnsupportedProtocol, WsStatusLine.Http09NotAllowed);
        }
    }

    /// <summary>Reads what has arrived, 0 meaning the peer closed.</summary>
    private static async ValueTask<int> ReceiveAsync(IConnection connection, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        try
        {
            return await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException exception)
        {
            throw WsIoFailures.ReceiveFailed(exception);
        }
    }
}
