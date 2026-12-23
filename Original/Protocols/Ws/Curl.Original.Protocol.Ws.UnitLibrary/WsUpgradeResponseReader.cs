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
/// that cannot begin <c>HTTP/</c> fail with 1 as soon as they arrive (<see cref="WsStatusLine" />).
/// The limits are curl 8.24.0's on any HTTP reply (STD-538), as the HTTP library's: a line of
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

    private const int InitialBufferSize = 16384;

    /// <summary>Reads the reply head.</summary>
    /// <param name="connection">The connection the upgrade request was sent on.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The status code, the head and the bytes that followed it.</returns>
    /// <exception cref="WsTransferException">The reply ended early or curl refuses it.</exception>
    internal static async ValueTask<WsUpgradeResponse> ReadAsync(IConnection connection, CancellationToken cancellationToken)
    {
        var interimHeads = new List<byte>();
        byte[] pending = [];
        int interimStatusCode = 0;
        while (true)
        {
            WsUpgradeResponse head = await ReadHeadAsync(connection, pending, interimHeads, interimStatusCode, cancellationToken).ConfigureAwait(false);
            if (!IsInterim(head.StatusCode))
            {
                return head with { InterimHeads = [.. interimHeads] };
            }

            WsHeaderLines.FindRefusedLine(head.Head, out string? refusal);
            if (refusal is not null)
            {
                throw new WsTransferException(CurlExitCode.WeirdServerReply, refusal);
            }

            interimHeads.AddRange(head.Head);
            interimStatusCode = head.StatusCode;
            pending = head.Remaining;
        }
    }

    /// <summary>
    /// Whether a head of this status is skipped: curl 8.24.0 reads on past any <c>1xx</c> head but
    /// <c>101</c> to the head that follows it (measured with <c>103</c> and <c>100</c>, BL-6895).
    /// </summary>
    private static bool IsInterim(int statusCode) => statusCode is >= 100 and < 200 and not 101;

    /// <summary>
    /// Reads one head, starting from the bytes <paramref name="pending" /> that followed the one before it, holding it
    /// with <paramref name="earlierHeads" /> to the head limits.
    /// </summary>
    private static async ValueTask<WsUpgradeResponse> ReadHeadAsync(IConnection connection, byte[] pending, List<byte> earlierHeads, int earlierStatusCode, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[Math.Max(InitialBufferSize, pending.Length)];
        pending.CopyTo(buffer, 0);
        int received = pending.Length;
        int lineStart = 0;
        RefuseWhatCannotBeginAStatusLine(buffer.AsSpan(0, received));
        while (true)
        {
            int headLength = FindHeadEnd(buffer.AsSpan(0, received), ref lineStart, earlierHeads, earlierStatusCode);
            if (headLength > 0)
            {
                return Parse(buffer[..headLength], buffer[headLength..received]);
            }

            if (received == buffer.Length)
            {
                Array.Resize(ref buffer, buffer.Length * 2);
            }

            received += await ReceiveSomeAsync(connection, buffer.AsMemory(received), cancellationToken).ConfigureAwait(false);
            RefuseWhatCannotBeginAStatusLine(buffer.AsSpan(0, received));
        }
    }

    /// <summary>
    /// Finds the end of the head: the first empty line after the status line. Complete lines
    /// already scanned are skipped by advancing <paramref name="lineStart" />, and each new one is held to the limits.
    /// </summary>
    /// <param name="received">The bytes received so far.</param>
    /// <param name="lineStart">Where the first line not yet scanned starts.</param>
    /// <param name="earlierHeads">The interim heads before this one.</param>
    /// <param name="earlierStatusCode">The status code of the last of them, 0 when there is none.</param>
    /// <returns>The length of the head, blank line included, or 0 while it has not ended.</returns>
    /// <exception cref="WsTransferException">A line or the heads are too long.</exception>
    private static int FindHeadEnd(ReadOnlySpan<byte> received, ref int lineStart, List<byte> earlierHeads, int earlierStatusCode)
    {
        while (true)
        {
            int lineFeed = received[lineStart..].IndexOf((byte)'\n');
            int lineLength = lineFeed < 0 ? received.Length - lineStart : lineFeed + 1;
            if (lineLength >= MaximumLineLength)
            {
                throw HeadLimitPassed(CurlExitCode.TooLarge, LineTooLarge, received[..lineStart], earlierHeads, earlierStatusCode);
            }

            if (lineFeed < 0)
            {
                return 0;
            }

            bool isBlank = IsBlankLineAfterTheStatusLine(received, lineStart, lineFeed);
            lineStart += lineLength;
            HoldHeadsToLimit(received[..lineStart], earlierHeads, earlierStatusCode);
            if (isBlank)
            {
                return lineStart;
            }
        }
    }

    private static bool IsBlankLineAfterTheStatusLine(ReadOnlySpan<byte> received, int lineStart, int lineFeed) =>
        lineStart > 0 && (lineFeed == 0 || (lineFeed == 1 && received[lineStart] == '\r'));

    private static void HoldHeadsToLimit(ReadOnlySpan<byte> headSoFar, List<byte> earlierHeads, int earlierStatusCode)
    {
        int total = earlierHeads.Count + headSoFar.Length;
        if (total > MaximumHeadsLength)
        {
            string message = string.Create(CultureInfo.InvariantCulture, $"Too large response headers: {total} > {MaximumHeadsLength}");
            throw HeadLimitPassed(CurlExitCode.RecvError, message, headSoFar, earlierHeads, earlierStatusCode);
        }
    }

    /// <summary>
    /// The failure for a head limit, carrying the lines curl has read by then: the interim heads and
    /// <paramref name="headSoFar" />, whose status line, when whole, gives the status code.
    /// </summary>
    private static WsTransferException HeadLimitPassed(CurlExitCode exitCode, string message, ReadOnlySpan<byte> headSoFar, List<byte> earlierHeads, int earlierStatusCode) =>
        new(exitCode, message)
        {
            ReceivedHeads = [.. earlierHeads, .. headSoFar],
            StatusCode = headSoFar.IsEmpty ? earlierStatusCode : ParseStatusLine(headSoFar),
        };

    private static int ParseStatusLine(ReadOnlySpan<byte> head) =>
        WsStatusLine.ParseStatusCode(Encoding.Latin1.GetString(head[..head.IndexOf((byte)'\n')]).TrimEnd('\r'));

    private static void RefuseWhatCannotBeginAStatusLine(ReadOnlySpan<byte> received)
    {
        if (!WsStatusLine.CanBegin(received))
        {
            throw new WsTransferException(CurlExitCode.UnsupportedProtocol, WsStatusLine.Http09NotAllowed);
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

    private static WsUpgradeResponse Parse(byte[] head, byte[] remaining) =>
        new WsUpgradeResponse(ParseStatusLine(head), head, remaining);
}
