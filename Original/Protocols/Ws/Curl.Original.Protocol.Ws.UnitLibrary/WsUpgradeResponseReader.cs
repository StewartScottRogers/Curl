using System.Globalization;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Reads the reply to an upgrade request from the connection up to the blank line that ends
/// its head, keeping any bytes that arrived after it for the frame reader (ADR-0128).
/// </summary>
/// <remarks>
/// Lines may end in CRLF or a bare LF. Measured (BL-580): a connection closed before the head
/// ends, with or without bytes received, fails with 52, <c>Empty reply from server</c>; bytes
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
            if (!IsInterim(head.StatusCode))
            {
                return head with { InterimHeads = received.BytesBefore(headStart) };
            }

            int acceptedLength = WsHeaderLines.FindRefusedLine(head.Head, out string? refusal);
            if (refusal is not null)
            {
                received.CutTo(headStart + acceptedLength);
                throw new WsTransferException(CurlExitCode.WeirdServerReply, refusal);
            }

            pending = head.Remaining;
        }
    }

    /// <summary>
    /// Whether a head of this status is skipped: curl 8.24.0 reads on past any <c>1xx</c> head but
    /// <c>101</c> to the head that follows it (measured with <c>103</c> and <c>100</c>, BL-6895).
    /// </summary>
    private static bool IsInterim(int statusCode) => statusCode is >= 100 and < 200 and not 101;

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
        bool afterInterimHead = heads.Length > 0;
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

            received += await ReceiveSomeAsync(connection, buffer.AsMemory(received), cancellationToken).ConfigureAwait(false);
            if (lineStart == 0)
            {
                RefuseWhatCannotBeginAStatusLine(buffer.AsSpan(0, received), afterInterimHead);
            }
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
            int lineFeed = received[lineStart..].IndexOf((byte)'\n');
            int lineLength = lineFeed < 0 ? received.Length - lineStart : lineFeed + 1;
            if (lineLength >= MaximumLineLength)
            {
                throw new WsTransferException(CurlExitCode.TooLarge, LineTooLarge);
            }

            if (lineFeed < 0)
            {
                return 0;
            }

            bool isBlank = IsBlankLineAfterTheStatusLine(received, lineStart, lineFeed);
            ReadOnlySpan<byte> line = received.Slice(lineStart, lineLength);
            if (lineStart == 0)
            {
                heads.StartHead(Encoding.Latin1.GetString(line[..lineFeed]).TrimEnd('\r'));
            }

            heads.Add(line);
            lineStart += lineLength;
            HoldHeadsToLimit(heads.Length);
            if (isBlank)
            {
                return lineStart;
            }
        }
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
            throw afterInterimHead
                ? new WsTransferException(CurlExitCode.WeirdServerReply, InvalidStatusLine)
                : new WsTransferException(CurlExitCode.UnsupportedProtocol, WsStatusLine.Http09NotAllowed);
        }
    }

    /// <summary>Reads at least one byte, a connection closed before the head ends being an empty reply.</summary>
    private static async ValueTask<int> ReceiveSomeAsync(IConnection connection, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        try
        {
            int read = await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            return read > 0 ? read : throw new WsTransferException(CurlExitCode.GotNothing, EmptyReply);
        }
        catch (IOException exception)
        {
            throw WsIoFailures.ReceiveFailed(exception);
        }
    }
}
