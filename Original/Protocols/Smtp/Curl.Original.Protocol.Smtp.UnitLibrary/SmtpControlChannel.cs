using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Sends commands on an SMTP connection and reads its replies, a line at a time.
/// </summary>
/// <param name="connection">The connection; the caller owns and disposes it.</param>
/// <param name="events">
/// Where <c>-v</c> and <c>--trace</c> learn of each command sent, as a request header, each
/// line read, as a response header, and each piece of the message, as data sent.
/// </param>
/// <param name="cancellationToken">Cancels every send and read, until <see cref="CancellationToken" /> is set.</param>
/// <param name="diagnosticLog">
/// Where each command sent and each complete reply's code are logged at <c>verbose</c>
/// (ADR-0222), a command as its sender says it may be logged.
/// </param>
/// <param name="dumpHeaderOutput">
/// The <c>-D</c> stream, which gets every line read before <c>QUIT</c>, skipped or not, byte
/// for byte with its line end, as curl 8.21.0 writes each there (BL-1134); or
/// <see langword="null" /> without <c>-D</c>.
/// </param>
/// <remarks>
/// Commands and replies are Latin-1, so every byte of a percent-decoded <c>EHLO</c> domain
/// reaches the server unchanged, as curl sends it. As measured on curl 8.21.0 (BL-540): a
/// line ends at LF, with a CR before it dropped; a reply line starts with three digits; a
/// line whose fourth character is a space, or that is exactly four characters long before
/// its LF (<c>220</c> and a CR), ends the reply; a <c>-</c> there continues it; and any
/// other line is skipped. Every line read is reported with its line end, skipped or not, and
/// <c>QUIT</c> and its reply are not reported at all, as curl 8.21.0 sends them once the
/// transfer is over (BL-546).
/// </remarks>
internal sealed class SmtpControlChannel(
    IConnection connection,
    ITransferEvents events,
    CancellationToken cancellationToken,
    IDiagnosticLog diagnosticLog,
    Stream? dumpHeaderOutput = null)
{
    private const int ReadBufferSize = 4096;

    /// <summary>How long the wait for <c>QUIT</c>'s reply lasts: curl's disconnect waits two seconds, measured with curl 8.24.0 (BL-7058).</summary>
    private static readonly TimeSpan QuitReplyTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The most bytes a reply line may hold before its LF, so that the line with its LF is
    /// at most 65535 bytes: measured on curl 8.21.0, one byte more fails with exit 100.
    /// </summary>
    private const int MaxLineBytes = 65535;

    private readonly byte[] buffer = new byte[ReadBufferSize];

    private int bufferStart;

    private int bufferEnd;

    /// <summary>Where lines are reported: <c>events</c> until <see cref="QuitAsync" />, nowhere after.</summary>
    private ITransferEvents reporting = events;

    /// <summary>Where lines are dumped: the <c>-D</c> stream until <see cref="QuitAsync" />, nowhere after.</summary>
    private Stream? dumping = dumpHeaderOutput;

    private bool recordsColonLines = true;

    /// <summary>
    /// The reply lines read before <see cref="QuitAsync" /> that contain a colon, split at the
    /// first one, continuation lines included: curl counts each as a header in
    /// <c>%{num_headers}</c> (STD-324).
    /// </summary>
    public List<KeyValuePair<string, string>> ColonReplyLines { get; } = [];

    /// <summary>
    /// Gets the <c>--trace-config smtp</c> lines the session writes as it steps (BL-1163);
    /// <see cref="SmtpStateTrace.Off" /> unless the handler traces its state machine.
    /// </summary>
    public SmtpStateTrace Trace { get; init; } = SmtpStateTrace.Off;

    /// <summary>
    /// Gets whether <see cref="QuitAsync" /> has sent <c>QUIT</c>, so a failed transfer ends
    /// with curl's <c>shutting down</c> line rather than its <c>closing</c> one.
    /// </summary>
    public bool QuitSent { get; private set; }

    /// <summary>Gets or sets whether the greeting, <c>EHLO</c> and any <c>AUTH</c> are over, so the session is open.</summary>
    public bool IsSessionOpen { get; set; }

    /// <summary>Gets or sets whether the message and its end-of-data mark are sent, so only the reply to it is left.</summary>
    public bool MessageSent { get; set; }

    /// <summary>
    /// Gets the connection commands are sent on and replies read from: the one the channel
    /// was built with until <see cref="SwitchTo(IConnection)" />.
    /// </summary>
    public IConnection Connection => connection;

    /// <summary>
    /// Gets the code of the last complete reply read, or 0 before the first.
    /// </summary>
    public int LastReplyCode { get; private set; }

    /// <summary>
    /// Gets the code <c>%{response_code}</c> keeps when a wait for the server times out, as curl 8.24.0
    /// reports it: the <c>354</c> that accepted <c>DATA</c> while nothing of the next reply has arrived (STD-514),
    /// the <c>220</c> that accepted <c>STARTTLS</c> during its TLS handshake, and 0 (<c>000</c>) otherwise (STD-582).
    /// </summary>
    public int ReplyCodeKeptByTimeout =>
        IsSecuringConnection || (LastReplyCode == DataAcceptedCode && !IsReplyUnfinished) ? LastReplyCode : 0;

    /// <summary>
    /// Gets whether bytes of a reply have arrived that did not complete it, after which curl 8.24.0 reports
    /// <c>%{response_code}</c> <c>000</c> whatever ends the wait (STD-582).
    /// </summary>
    public bool IsReplyUnfinished { get; private set; }

    /// <summary>Gets or sets whether the TLS handshake <c>STARTTLS</c> started is under way; <see cref="SwitchTo(IConnection)" /> ends it.</summary>
    public bool IsSecuringConnection { get; set; }

    /// <summary>Gets the bytes <see cref="SendBytesAsync" /> has sent: the message, as <c>%{size_upload}</c> counts it.</summary>
    public long MessageBytesSent { get; private set; }

    private const int DataAcceptedCode = 354;

    /// <summary>Gets what the last read from the connection threw, or <see langword="null" /> when it did not throw (STD-414).</summary>
    public IOException? LastReadFailure { get; private set; }

    /// <summary>
    /// Gets whether bytes past the last reply have already been read: a reply the server
    /// pipelined behind it, which curl 8.21.0 refuses after <c>STARTTLS</c> (BL-1985).
    /// </summary>
    public bool HasBufferedBytes => bufferStart < bufferEnd;

    /// <summary>
    /// Carries on over <paramref name="secured" />, the connection after <c>STARTTLS</c>
    /// upgraded it to TLS.
    /// </summary>
    /// <param name="secured">The upgraded connection; the caller owns it.</param>
    public void SwitchTo(IConnection secured)
    {
        connection = secured;
        IsSecuringConnection = false;
    }

    /// <summary>
    /// Gets or sets the token that cancels every send and read: the connect phase's while the
    /// session opens, so <c>--connect-timeout</c> bounds the greeting and the login (BL-3532).
    /// </summary>
    public CancellationToken CancellationToken { get; set; } = cancellationToken;

    /// <summary>Gets or sets the clock that times the wait for <c>QUIT</c>'s reply.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>How long a read waits for the server before ending the transfer as <see cref="ServerResponseTimeoutException" />: curl's pingpong timeout (STD-439).</summary>
    public TimeSpan ServerResponseTimeout { get; init; } = Timeout.InfiniteTimeSpan;

    /// <summary>
    /// Sends <paramref name="command" /> followed by CRLF.
    /// </summary>
    /// <param name="command">The command line without its line end, such as <c>EHLO x</c>.</param>
    /// <param name="logged">
    /// What the diagnostic log says was sent when <paramref name="command" /> carries a
    /// credential, or <see langword="null" /> to log <paramref name="command" /> itself.
    /// </param>
    /// <returns>A task that completes once the command is sent.</returns>
    /// <exception cref="SmtpSendFailedException">The write failed with an <see cref="IOException" /> (exit 55).</exception>
    public async ValueTask SendAsync(string command, string? logged = null)
    {
        SmtpDiagnosticLogLines.CommandSent(diagnosticLog, logged ?? command);
        byte[] bytes = Encoding.Latin1.GetBytes(command + "\r\n");
        await WriteAsync(bytes).ConfigureAwait(false);
        reporting.ReportRequestHeader(bytes);
    }

    /// <summary>
    /// Sends <paramref name="bytes" /> as they are, such as a piece of the message after
    /// <c>DATA</c>, reported as data sent.
    /// </summary>
    /// <param name="bytes">The bytes to send.</param>
    /// <returns>A task that completes once the bytes are sent.</returns>
    /// <exception cref="SmtpSendFailedException">The write failed with an <see cref="IOException" /> (exit 55).</exception>
    public async ValueTask SendBytesAsync(ReadOnlyMemory<byte> bytes)
    {
        await WriteAsync(bytes).ConfigureAwait(false);
        reporting.ReportDataSent(bytes.Span);
        MessageBytesSent += bytes.Length;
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
    /// <exception cref="SmtpNulByteInReplyException">
    /// A line held a NUL byte, as curl refuses with exit 8; the line is not reported.
    /// </exception>
    public ValueTask<SmtpReply?> ReadReplyAsync() => ReadReplyAsync(static _ => ValueTask.CompletedTask);

    /// <summary>
    /// Reads the next complete reply, handing each continuation line to
    /// <paramref name="continuationRead" /> as soon as it arrives, as curl writes the
    /// continuation lines of a command's reply before it has seen the final one (BL-543).
    /// </summary>
    /// <param name="continuationRead">
    /// Receives each continuation line exactly as it arrived, with its line end.
    /// </param>
    /// <returns>
    /// The reply, or <see langword="null" /> when the server closed the connection or a
    /// read failed with an <see cref="IOException" /> before the reply was complete.
    /// </returns>
    /// <exception cref="InvalidDataException">
    /// A line reached 65536 bytes, its CR and LF included, as curl refuses with exit 100.
    /// </exception>
    public async ValueTask<SmtpReply?> ReadReplyAsync(Func<string, ValueTask> continuationRead)
    {
        var lines = new List<string>();
        IsReplyUnfinished = false;
        while (await ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            if (!StartsWithCode(line))
            {
                continue;
            }

            if (line.Length == 4 || line[3] == ' ')
            {
                lines.Add(line.TrimEnd('\r'));
                LastReplyCode = int.Parse(line.AsSpan(0, 3), provider: null);
                IsReplyUnfinished = false;
                SmtpDiagnosticLogLines.ReplyRead(diagnosticLog, LastReplyCode);
                return new SmtpReply(LastReplyCode, lines) { FinalLine = line + "\n" };
            }

            if (line[3] == '-')
            {
                lines.Add(line.TrimEnd('\r'));
                await continuationRead(line + "\n").ConfigureAwait(false);
            }
        }

        return null;
    }

    /// <summary>
    /// Gets or sets the session that keeps the connection for the next URL after a success
    /// (BL-3181), or <see langword="null" /> for a connection that always ends with <c>QUIT</c>.
    /// </summary>
    public SmtpKeptConnection? KeptConnection { get; set; }

    /// <summary>
    /// Hands the connection to the run's connection cache, sending no <c>QUIT</c>, when
    /// <paramref name="succeeded" /> is set and <see cref="KeptConnection" /> can keep it, as curl
    /// keeps a connection its <c>smtp_done</c> leaves valid (BL-3181); otherwise sends <c>QUIT</c>
    /// and reads its reply, ignoring whatever it says and a reply line that is too long or holds
    /// a NUL byte, and a <c>QUIT</c> that cannot be sent, as curl does once the session is open.
    /// Neither is reported, and nothing is after them: curl sends <c>QUIT</c> once the transfer
    /// is over, where <c>-v</c> does not see it.
    /// </summary>
    /// <param name="succeeded">Whether the transfer succeeded.</param>
    /// <returns>A task that completes once the connection is kept or <c>QUIT</c>'s reply is read.</returns>
    public async ValueTask QuitOrKeepAsync(bool succeeded)
    {
        if (succeeded && KeptConnection is { } kept && kept.TryKeep(connection))
        {
            return;
        }

        await QuitAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Sends <c>QUIT</c> and reads its reply after a failure curl 8.24.0 still says goodbye after once the connect
    /// phase is over: a NUL byte (STD-415), a reply line that is too long, the server response timeout, and a wait for
    /// the reply to the message that <c>-m</c> ended (STD-587), and the server closing before a reply is complete (BL-7544). The same failures in the greeting, <c>EHLO</c> or login
    /// send nothing.
    /// </summary>
    /// <returns>A task that completes once <c>QUIT</c>'s reply is read.</returns>
    public ValueTask QuitAfterFailureAsync() => QuitAsync();

    /// <summary>Sends <c>QUIT</c> and reads its reply as <see cref="QuitOrKeepAsync" /> describes.</summary>
    private async ValueTask QuitAsync()
    {
        reporting = NoTransferEvents.Instance;
        dumping = null;
        recordsColonLines = false;
        QuitSent = true;
        CancellationToken transferToken = CancellationToken;
        using var limit = new CancellationTokenSource(QuitReplyTimeout, TimeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(transferToken.IsCancellationRequested ? default : transferToken, limit.Token);
        CancellationToken = linked.Token;
        try
        {
            await SendAsync("QUIT").ConfigureAwait(false);
            await ReadReplyAsync().ConfigureAwait(false);
        }
        catch (SmtpSendFailedException)
        {
        }
        catch (SmtpReplyMissingException)
        {
            // A server that closed answers nothing, and that changes nothing (BL-7544).
        }
        catch (InvalidDataException)
        {
        }
        catch (SmtpNulByteInReplyException)
        {
        }
        catch (OperationCanceledException)
        {
            // A QUIT reply that never comes, or a -m that has run out, never replaces the transfer's own result (STD-411).
        }
        catch (ServerResponseTimeoutException)
        {
            // The end-of-session reply outlasting the server response timeout changes nothing either.
        }
        finally
        {
            CancellationToken = transferToken;
        }
    }

    /// <summary>Writes and flushes <paramref name="bytes" />, turning an <see cref="IOException" /> into an <see cref="SmtpSendFailedException" />.</summary>
    private async ValueTask WriteAsync(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            await connection.WriteAsync(bytes, CancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(CancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            throw new SmtpSendFailedException(failure);
        }
    }

    private static bool StartsWithCode(string line) =>
        line.Length >= 4 && char.IsAsciiDigit(line[0]) && char.IsAsciiDigit(line[1]) && char.IsAsciiDigit(line[2]);

    /// <summary>
    /// Reads one line up to its LF, without the LF but with any CR before it, so that the
    /// caller can tell <c>220</c> and a CR, a complete reply, from <c>220</c> alone. The line
    /// is reported with its LF as a response header and written to the <c>-D</c> stream.
    /// </summary>
    private async ValueTask<string?> ReadLineAsync()
    {
        var line = new List<byte>();
        while (bufferStart < bufferEnd || await TryFillAsync().ConfigureAwait(false))
        {
            if (line.Count >= MaxLineBytes)
            {
                throw new InvalidDataException("An SMTP reply line reached 65536 bytes.");
            }

            byte next = buffer[bufferStart++];
            IsReplyUnfinished = true;
            line.Add(next);
            if (next == (byte)'\n')
            {
                byte[] bytes = [.. line];
                if (Array.IndexOf(bytes, (byte)0) >= 0)
                {
                    throw new SmtpNulByteInReplyException();
                }

                reporting.ReportResponseHeader(bytes);
                RecordColonLine(bytes);
                if (dumping is { } dump)
                {
                    await dump.WriteAsync(bytes, CancellationToken).ConfigureAwait(false);
                }

                return Encoding.Latin1.GetString(bytes, 0, bytes.Length - 1);
            }
        }

        return null;
    }

    private void RecordColonLine(byte[] line)
    {
        int colon = Array.IndexOf(line, (byte)':');
        if (recordsColonLines && colon >= 0)
        {
            string text = Encoding.Latin1.GetString(line);
            ColonReplyLines.Add(new(text[..colon], text[(colon + 1)..].Trim()));
        }
    }

    private async ValueTask<bool> TryFillAsync()
    {
        bufferStart = 0;
        LastReadFailure = null;
        try
        {
            bufferEnd = await ServerResponseRead.ReadAsync(connection, buffer, ServerResponseTimeout, TimeProvider, CancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            LastReadFailure = failure;
            bufferEnd = 0;
        }

        return bufferEnd > 0;
    }
}
