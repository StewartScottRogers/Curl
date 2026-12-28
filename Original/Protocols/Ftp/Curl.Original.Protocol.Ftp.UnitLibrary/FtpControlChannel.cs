using System.Globalization;
using System.Net.Sockets;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Sends commands on an FTP control connection and reads its replies, a line at a time.
/// </summary>
/// <param name="connection">The control connection; the caller owns and disposes it.</param>
/// <param name="events">
/// Where <c>-v</c> and <c>--trace</c> learn of each command sent, as a request header, and
/// each reply line read, as a response header.
/// </param>
/// <param name="cancellationToken">Cancels every send and every wait for a read, until <see cref="CancellationToken" /> is set.</param>
/// <param name="diagnostics">
/// Where the diagnostic log learns of each command sent and each reply read, at
/// <c>verbose</c> (BL-924).
/// </param>
/// <param name="dumpHeaderOutput">
/// The <c>-D</c> stream alone, <see cref="ITransferContext.DumpHeaderOutput" />, or
/// <see langword="null" /> without <c>-D</c>: each reply line reported is also written there,
/// as curl 8.21.0 passes it as <c>CLIENTWRITE_INFO</c> (BL-1131).
/// </param>
/// <remarks>
/// Commands and replies are Latin-1, so every byte of a percent-decoded path reaches the
/// server unchanged, as curl sends it. A reply ends at the first line that starts with
/// three digits and a space; the lines before it, such as the <c>220-</c> lines of a
/// multi-line greeting or a bare <c>331</c>, are skipped, as curl skips them. A line ends
/// at LF, with a CR before it dropped. As measured on curl 8.21.0 (BL-930), every command
/// sent is reported with its CRLF, <c>PASS</c>'s password in clear, and every complete line
/// read with its line end, skipped or not.
/// </remarks>
internal sealed class FtpControlChannel(IConnection connection, ITransferEvents events, CancellationToken cancellationToken, FtpDiagnosticLog diagnostics, Stream? dumpHeaderOutput)
{
    /// <summary>
    /// The reply lines read that contain a colon, split at
    /// the first one: curl counts each as a header in <c>%{num_headers}</c> (BL-5470).
    /// </summary>
    public List<KeyValuePair<string, string>> ColonReplyLines { get; } = [];

    private const int ReadBufferSize = 4096;

    /// <summary>
    /// Gets a value indicating whether the last read from the server failed because the peer reset the connection,
    /// which curl words as <c>Recv failure</c>, rather than because it ended the connection, which curl words as
    /// <c>response reading failed</c> (measured with curl 8.22.0 on Windows, STD-513).
    /// </summary>
    public bool ReadFailedByReset { get; private set; }

    /// <summary>
    /// Gets the connection commands are sent on and replies read from: the one the channel
    /// was built with until <see cref="SwitchTo(IConnection)" />.
    /// </summary>
    public IConnection Connection => connection;

    /// <summary>
    /// Carries on over <paramref name="secured" />, the control connection after
    /// <c>AUTH</c> upgraded it to TLS.
    /// </summary>
    /// <param name="secured">The upgraded connection; the caller owns it.</param>
    public void SwitchTo(IConnection secured) => connection = secured;

    /// <summary>
    /// Leaves the next command out of <c>-v</c> and <c>--trace</c>, as curl 8.24.0 writes no <c>&gt; USER</c> line for the
    /// command that follows an accepted <c>AUTH</c> (BL-7517).
    /// </summary>
    public void LeaveNextCommandUnreported() => leavesNextCommandUnreported = true;

    private bool leavesNextCommandUnreported;

    private void ReportSent(byte[] line)
    {
        if (!leavesNextCommandUnreported)
        {
            events.ReportRequestHeader(line);
        }

        leavesNextCommandUnreported = false;
    }

    /// <summary>
    /// Gets or sets the token that cancels every send and every wait for a read: the connect
    /// phase's limit while the session logs in, the transfer's afterwards (BL-512).
    /// </summary>
    public CancellationToken CancellationToken { get; set; } = cancellationToken;

    /// <summary>
    /// The most bytes a reply line may hold before its LF, so that the line with its LF is
    /// at most 65535 bytes: measured on curl 8.21.0, one byte more fails with exit 100.
    /// </summary>
    private const int MaxLineBytes = 65535;

    private readonly byte[] buffer = new byte[ReadBufferSize];

    private int bufferStart;

    private int bufferEnd;

    /// <summary>The read <see cref="WaitForBytesAsync" /> or <see cref="ReadFirst" /> left, which the next reply takes over.</summary>
    private Task<bool>? pendingFill;

    /// <summary>The bytes the reply being read has taken so far, line ends included.</summary>
    private int replyByteCount;

    /// <summary>
    /// Sends <paramref name="command" /> followed by CRLF.
    /// </summary>
    /// <param name="command">The command line without its line end, such as <c>TYPE I</c>.</param>
    /// <returns>
    /// <see langword="null" /> when it was sent; the <see cref="IOException" /> the
    /// connection failed with otherwise, so a reset can be told from any other failure.
    /// </returns>
    public async ValueTask<IOException?> SendAsync(string command)
    {
        byte[] line = Encoding.Latin1.GetBytes(command + "\r\n");
        try
        {
            await connection.WriteAsync(line, CancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(CancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            return failure;
        }

        ReportSent(line);
        diagnostics.CommandSent(command);
        return null;
    }

    /// <summary>
    /// Whether the bytes already read past the last reply start a 4xx or 5xx reply, as curl
    /// 8.21.0's <c>ReceivedServerConnect</c> checks its cached response while it waits for an
    /// active-mode data connection (BL-1978).
    /// </summary>
    public bool HasBufferedNegativeReply => bufferStart < bufferEnd && buffer[bufferStart] > (byte)'3';

    /// <summary>
    /// Takes what the next user of a kept connection reads before anything more from it: the
    /// bytes read past the last reply (BL-1981), or, when a read
    /// <see cref="WaitForBytesAsync" /> started is still running, the bytes that read will give,
    /// so no reply goes to a reader nothing listens to (BL-6138).
    /// </summary>
    /// <returns>The bytes, completed unless that read still runs; empty when the connection ends.</returns>
    public Task<byte[]> TakeUnreadBytesAsync()
    {
        Task<bool>? fill = pendingFill;
        pendingFill = null;
        return fill is { IsCompleted: false } ? BytesReadByAsync(fill) : Task.FromResult(buffer[bufferStart..bufferEnd]);
    }

    private async Task<byte[]> BytesReadByAsync(Task<bool> fill)
    {
        await fill.ConfigureAwait(false);
        return buffer[bufferStart..bufferEnd];
    }

    /// <summary>
    /// Whether bytes past the last reply have already been read: a reply the server pipelined
    /// behind it, which curl 8.21.0 refuses after <c>AUTH</c> (BL-1985).
    /// </summary>
    public bool HasBufferedBytes => bufferStart < bufferEnd;

    /// <summary>
    /// Reads <paramref name="unread" /> before anything more from the connection: what a
    /// previous transfer on the kept connection took from it past its last reply, as
    /// <see cref="TakeUnreadBytesAsync" /> gave it. Called before any read.
    /// </summary>
    /// <param name="unread">The bytes, at most a buffer's worth, which may still be being read.</param>
    public void ReadFirst(Task<byte[]> unread)
    {
        Task<bool> taken = BufferAsync(unread);

        // Bytes already here are in the buffer; a read still running answers the next fill.
        pendingFill = taken.IsCompleted ? null : taken;
    }

    private async Task<bool> BufferAsync(Task<byte[]> unread)
    {
        byte[] bytes = await unread.ConfigureAwait(false);
        bytes.CopyTo(buffer, 0);
        bufferStart = 0;
        bufferEnd = bytes.Length;
        return bytes.Length > 0;
    }

    /// <summary>
    /// Reads the next complete reply.
    /// </summary>
    /// <returns>
    /// The reply, or <see langword="null" /> when the server closed the connection or a
    /// read failed with an <see cref="IOException" /> before the reply was complete.
    /// </returns>
    /// <exception cref="InvalidDataException">
    /// A line reached 65536 bytes, its CR and LF included, as curl refuses with exit 100.
    /// </exception>
    /// <exception cref="FtpReplyNulByteException">
    /// A complete line held a NUL byte, as curl refuses with exit 8; the line is not reported.
    /// </exception>
    /// <exception cref="FtpReplyLineWriteException">
    /// The <c>-D</c> stream refused a line, as curl ends with exit 23.
    /// </exception>
    public async ValueTask<FtpReply?> ReadReplyAsync()
    {
        string? firstLine = null;
        replyByteCount = 0;
        while (await ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            firstLine ??= line;
            if (TryParseLastLine(line, out int code))
            {
                if (heldLines is null)
                {
                    diagnostics.ReplyRead(code, firstLine);
                }
                else
                {
                    heldFirstLine = firstLine;
                }

                return new FtpReply(code, line) { ByteCount = replyByteCount };
            }
        }

        return null;
    }

    /// <summary>The lines of the reply <see cref="ReadReplyHeldAsync" /> is reading, shown by none until released.</summary>
    private List<byte[]>? heldLines;

    private string? heldFirstLine;

    /// <summary>
    /// Reads the next complete reply without showing it on <c>-v</c>, <c>--trace</c> or in the
    /// <c>-D</c> file: <see cref="ReleaseHeldReplyAsync" /> shows it, and a reply it never
    /// releases is never shown, as curl never reads a reply it has already decided to ignore.
    /// </summary>
    /// <returns>The reply, or <see langword="null" /> as <see cref="ReadReplyAsync" /> returns.</returns>
    public async ValueTask<FtpReply?> ReadReplyHeldAsync()
    {
        heldLines = [];
        heldFirstLine = null;
        return await ReadReplyAsync().ConfigureAwait(false);
    }

    /// <summary>Forgets what <see cref="ReadReplyHeldAsync" /> read, showing none of it, and reads normally again.</summary>
    public void DiscardHeldReply() => heldLines = null;

    /// <summary>
    /// Shows the reply <see cref="ReadReplyHeldAsync" /> read as <see cref="ReadReplyAsync" /> would have.
    /// </summary>
    /// <param name="reply">The reply <see cref="ReadReplyHeldAsync" /> returned.</param>
    public async ValueTask ReleaseHeldReplyAsync(FtpReply reply)
    {
        List<byte[]> lines = heldLines!;
        heldLines = null;
        foreach (byte[] line in lines)
        {
            await ReportLineAsync(line).ConfigureAwait(false);
        }

        diagnostics.ReplyRead(reply.Code, heldFirstLine!);
    }

    private async ValueTask ReportLineAsync(byte[] bytes)
    {
        events.ReportResponseHeader(bytes);
        RecordColonLine(bytes);
        await WriteToDumpHeaderOutputAsync(bytes).ConfigureAwait(false);
    }

    private static bool TryParseLastLine(string line, out int code)
    {
        code = 0;
        return line.Length >= 4
            && line[3] == ' '
            && int.TryParse(line.AsSpan(0, 3), NumberStyles.None, CultureInfo.InvariantCulture, out code);
    }

    private async ValueTask<string?> ReadLineAsync()
    {
        var line = new List<byte>();
        while (bufferStart < bufferEnd || await TryFillAsync().ConfigureAwait(false))
        {
            if (line.Count >= MaxLineBytes)
            {
                throw new InvalidDataException("An FTP reply line reached 65536 bytes.");
            }

            byte next = buffer[bufferStart++];

            // A byte is here, so a read WaitForBytesAsync started has delivered: kept, it would
            // answer the next fill without reading and a stale buffer byte would be taken.
            pendingFill = null;
            if (next == (byte)'\n')
            {
                line.Add(next);
                byte[] bytes = [.. line];
                if (Array.IndexOf(bytes, (byte)0) >= 0)
                {
                    throw new FtpReplyNulByteException();
                }

                replyByteCount += bytes.Length;
                if (heldLines is null)
                {
                    await ReportLineAsync(bytes).ConfigureAwait(false);
                }
                else
                {
                    heldLines.Add(bytes);
                }

                return Encoding.Latin1.GetString(bytes, 0, bytes.Length - 1).TrimEnd('\r');
            }

            line.Add(next);
        }

        return null;
    }

    private void RecordColonLine(byte[] line)
    {
        int colon = Array.IndexOf(line, (byte)':');
        if (colon >= 0)
        {
            string text = Encoding.Latin1.GetString(line);
            ColonReplyLines.Add(new(text[..colon], text[(colon + 1)..].Trim()));
        }
    }

    private async ValueTask WriteToDumpHeaderOutputAsync(byte[] line)
    {
        if (dumpHeaderOutput is null)
        {
            return;
        }

        try
        {
            await dumpHeaderOutput.WriteAsync(line, CancellationToken).ConfigureAwait(false);
        }
        catch (IOException refused)
        {
            throw new FtpReplyLineWriteException(line.Length, refused);
        }
    }

    /// <summary>
    /// Starts reading the next bytes from the connection, which the next reply then reads
    /// first, so the server's control connection can be watched while the active-mode data
    /// connection is awaited, as curl 8.22.0's <c>ReceivedServerConnect</c> polls it (CGR-099).
    /// Called only with no bytes buffered and no such read pending.
    /// </summary>
    /// <returns>A task whose result says whether any bytes arrived.</returns>
    /// <remarks>
    /// No token cancels this read itself, because a kept connection may hand it to a later
    /// transfer, which the token of the transfer that started it must not fail: each wait for it
    /// is cancelled by <see cref="CancellationToken" /> as it is then, and closing the connection
    /// ends the read (BL-6148).
    /// </remarks>
    public Task<bool> WaitForBytesAsync() => pendingFill = FillAsync(CancellationToken.None);

    private async ValueTask<bool> TryFillAsync()
    {
        if (pendingFill is not { } pending)
        {
            return await FillAsync(CancellationToken).ConfigureAwait(false);
        }

        // A cancelled wait leaves the read pending, so no second read starts beside it.
        bool filled = await pending.WaitAsync(CancellationToken).ConfigureAwait(false);
        pendingFill = null;
        return filled;
    }

    private async Task<bool> FillAsync(CancellationToken readToken)
    {
        bufferStart = 0;
        bufferEnd = 0;
        ReadFailedByReset = false;
        try
        {
            bufferEnd = await connection.ReadAsync(buffer, readToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            bufferEnd = 0;
            ReadFailedByReset = failure.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionReset };
        }

        return bufferEnd > 0;
    }
}
