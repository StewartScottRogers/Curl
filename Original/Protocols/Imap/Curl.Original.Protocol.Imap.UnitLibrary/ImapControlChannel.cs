using System.Globalization;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Sends tagged commands on an IMAP connection and reads their responses, a line at a time.
/// </summary>
/// <param name="connection">The connection; the caller owns and disposes it.</param>
/// <param name="events">Where <c>-v</c> and <c>--trace</c> learn of each line and literal piece sent and each line read.</param>
/// <param name="cancellationToken">Cancels every send and read, until <see cref="CancellationToken" /> is set.</param>
/// <param name="diagnosticLog">
/// Where each line sent and each tagged response's or continuation's status are logged at
/// <c>verbose</c> (ADR-0222), a line as its sender says it may be logged;
/// <see langword="null" /> logs nothing.
/// </param>
/// <param name="dumpHeaderOutput">
/// The <c>-D</c> stream alone (<see cref="ITransferContext.DumpHeaderOutput" />), where every
/// line read is written as it is reported to <c>-v</c>, or <see langword="null" /> without <c>-D</c>.
/// </param>
/// <param name="tagLetter">
/// The letter every tag starts with: <c>A</c> plus the connection's number modulo 26, as curl
/// 8.21.0's <c>imap.c</c> tags a second connection's commands <c>B001</c>, ... (BL-1987).
/// </param>
/// <param name="commandsSent">
/// The commands already sent on the connection, which the tags count on from: <c>0</c> on a
/// new connection, more on one a previous URL left intact (BL-1987).
/// </param>
/// <remarks>
/// <para>
/// Commands and responses are Latin-1. As curl 8.21.0 does (<c>lib/imap.c</c>, measured in
/// BL-553): each command is tagged with the tag letter and a three-digit number that starts at
/// <c>001</c> and wraps from <c>255</c> to <c>000</c>, curl counting in an unsigned char; the
/// greeting is read as the response tagged <c>*</c>; a line ends at LF, with a CR before it
/// kept; a line starting with the tag and a space completes the response; a line starting
/// <c>* </c> is kept when the caller is interested in it and skipped otherwise; a
/// continuation (<c>+ </c>, or <c>+</c> and one character) is refused unless
/// <c>AUTHENTICATE</c> or <c>APPEND</c> is waiting for one; any other line
/// is skipped; and a line holding a NUL byte is refused before it is reported (BL-1119),
/// as <c>lib/pingpong.c</c> refuses it, while a streamed literal's bytes are not checked.
/// </para>
/// <para>
/// A kept untagged line ending in a literal, <c>{n}</c>, is followed by its n bytes and the
/// rest of the response, however the reads split them. curl reads a literal only in the
/// response it is waiting for; the others it reads as lines, and so does this channel.
/// </para>
/// <para>
/// For <c>-v</c> and <c>--trace</c> (BL-559), every line sent is reported with its CRLF as a
/// request header and every piece of a literal sent as data sent, once written; every line
/// read is reported with its LF as a response header, a literal's bytes included, split at
/// each LF as curl's line reader splits them; all until <see cref="StopReporting" />. The
/// bytes <see cref="ReadLiteralPieceAsync(long)" /> returns are the caller's to report. As
/// curl's pingpong reader does, a read takes at most 900 bytes, so the part of a
/// <c>FETCH</c> literal that arrives with its response line is at most what 900 bytes leave.
/// </para>
/// <para>
/// For <c>-D</c> (BL-1132), every line reported as a response header is also written, the
/// same bytes in the same order, to <c>dumpHeaderOutput</c>, until <see cref="StopReporting" />:
/// curl 8.21.0's <c>Curl_pp_readresp</c> passes each response line it reads to the client
/// writer as <c>CLIENTWRITE_INFO</c>, which reaches the <c>-D</c> file but not <c>-i</c>'s
/// output, and its <c>LOGOUT</c> answer reaches neither (measured 2026-10-01).
/// </para>
/// </remarks>
internal sealed class ImapControlChannel(
    IConnection connection,
    ITransferEvents events,
    CancellationToken cancellationToken,
    IDiagnosticLog? diagnosticLog = null,
    Stream? dumpHeaderOutput = null,
    char tagLetter = 'A',
    byte commandsSent = 0)
{
    /// <summary>The most bytes curl 8.21.0's pingpong reader takes in one read (measured, BL-559).</summary>
    private const int ReadBufferSize = 900;

    /// <summary>The most bytes one read of a streamed literal takes once the buffer is empty.</summary>
    private const int LiteralReadSize = 64 * 1024;

    /// <summary>
    /// The most bytes a response line may hold before its LF, literals included, so that
    /// the line with its LF is at most 65535 bytes: one byte more fails with exit 100, as
    /// curl's pingpong reader does for every line-based protocol.
    /// </summary>
    private const int MaxLineBytes = 65535;

    /// <summary>The most digits a literal's length is read from; a longer one is no literal.</summary>
    private const int MaxLiteralLengthDigits = 9;

    private readonly IDiagnosticLog log = diagnosticLog ?? NoDiagnosticLog.Instance;

    private readonly byte[] buffer = new byte[ReadBufferSize];

    private int bufferStart;

    private int bufferEnd;

    private byte commandId = commandsSent;

    /// <summary>Where lines are reported: <c>events</c> until <see cref="StopReporting" />, nowhere after.</summary>
    private ITransferEvents reporting = events;

    /// <summary>Where lines are written for <c>-D</c>: <c>dumpHeaderOutput</c> until <see cref="StopReporting" />, nowhere after.</summary>
    private Stream? dumpHeader = dumpHeaderOutput;

    /// <summary>
    /// The bytes of a literal read after its last LF, reported with the next line read, as
    /// curl's line reader sees them as that line's start.
    /// </summary>
    private readonly List<byte> unreportedLineStart = [];

    private byte[]? literalBuffer;

    /// <summary>
    /// Gets the connection commands are sent on and responses read from: the one the channel
    /// was built with until <see cref="SwitchTo(IConnection)" />.
    /// </summary>
    public IConnection Connection => connection;

    /// <summary>Gets the number of commands sent so far, counting those sent before the channel was built.</summary>
    public byte CommandsSent => commandId;

    /// <summary>
    /// Gets the tag the next response is completed by: <c>*</c> for the greeting, then the
    /// tag of the last command sent.
    /// </summary>
    public string Tag { get; private set; } = "*";

    /// <summary>
    /// Gets a value indicating whether bytes the server sent after the last complete
    /// response are already read and waiting, as curl's "pipelining" check after
    /// <c>STARTTLS</c> asks.
    /// </summary>
    public bool HasUnreadBytes => bufferStart < bufferEnd;

    /// <summary>Gets how many bytes are already read and waiting, as curl's receive buffer holds after a response line.</summary>
    public int UnreadByteCount => bufferEnd - bufferStart;

    /// <summary>
    /// Gets what the latest read of the connection threw, as a TCP reset does; <see langword="null" />
    /// when that read returned or ended cleanly, so an empty literal piece is a clean close or this failure (STD-413).
    /// </summary>
    public IOException? LastReadFailure { get; private set; }

    /// <summary>
    /// Carries on over <paramref name="secured" />, the connection after <c>STARTTLS</c>
    /// upgraded it to TLS.
    /// </summary>
    /// <param name="secured">The upgraded connection; the caller owns it.</param>
    public void SwitchTo(IConnection secured) => connection = secured;

    /// <summary>
    /// Gets or sets the token that cancels every send and read: the connect phase's while the
    /// session opens, so <c>--connect-timeout</c> bounds the greeting and the login (BL-3532).
    /// </summary>
    public CancellationToken CancellationToken { get; set; } = cancellationToken;

    /// <summary>Gets or sets the clock that times the wait for the end-of-session reply.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>How long a read waits for the server before ending the transfer as <see cref="ServerResponseTimeoutException" />: curl's pingpong timeout (STD-439).</summary>
    public TimeSpan ServerResponseTimeout { get; init; } = Timeout.InfiniteTimeSpan;

    /// <summary>How long the wait for the end-of-session reply lasts: curl's disconnect waits two seconds, measured with curl 8.24.0 (BL-7058).</summary>
    private static readonly TimeSpan ShutdownReplyTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Runs <paramref name="exchange" /> with a one-second limit on every send and read, restoring the transfer's token after;
    /// a reply that never comes, or a <c>-m</c> that has run out, ends the wait and never replaces the transfer's own result (STD-411).
    /// </summary>
    public async ValueTask RunShutdownBoundedAsync(Func<ValueTask> exchange)
    {
        CancellationToken transferToken = CancellationToken;
        using var limit = new CancellationTokenSource(ShutdownReplyTimeout, TimeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(transferToken.IsCancellationRequested ? default : transferToken, limit.Token);
        CancellationToken = linked.Token;
        try
        {
            await exchange().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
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

    /// <summary>
    /// Reports and writes nothing more: curl sends <c>LOGOUT</c> once the transfer is over,
    /// where neither <c>-v</c> nor the <c>-D</c> file sees it or its answer.
    /// </summary>
    public void StopReporting()
    {
        reporting = NoTransferEvents.Instance;
        dumpHeader = null;
    }

    /// <summary>
    /// Tags <paramref name="command" /> with the next tag and sends it followed by CRLF,
    /// reported as a request header once sent. A connection that fails with an
    /// <see cref="IOException" /> is left for the next <see cref="ReadResponseAsync" /> to
    /// find closed, and the command is not reported.
    /// </summary>
    /// <param name="command">The command without its tag or line end, such as <c>CAPABILITY</c>.</param>
    /// <param name="logged">
    /// What the diagnostic log says was sent, without the tag, when <paramref name="command" />
    /// carries a credential, or <see langword="null" /> to log <paramref name="command" /> itself.
    /// </param>
    /// <returns>A task that completes once the command is sent or the send has failed.</returns>
    public ValueTask SendCommandAsync(string command, string? logged = null)
    {
        commandId = unchecked((byte)(commandId + 1));
        Tag = string.Create(CultureInfo.InvariantCulture, $"{tagLetter}{commandId:D3}");
        return SendLineAsync(Tag + " " + command, Tag + " " + (logged ?? command));
    }

    /// <summary>
    /// Sends <paramref name="text" /> untagged, followed by CRLF, reported as a request header
    /// once sent: an answer to an <c>AUTHENTICATE</c> continuation, or the line end after an
    /// <c>APPEND</c> literal. A connection that fails with an <see cref="IOException" /> is
    /// left for the next <see cref="ReadResponseAsync" /> to find closed, and the line is not
    /// reported.
    /// </summary>
    /// <param name="text">The line without its line end.</param>
    /// <param name="logged">
    /// What the diagnostic log says was sent when <paramref name="text" /> carries a
    /// credential, or <see langword="null" /> to log <paramref name="text" /> itself.
    /// </param>
    /// <returns>A task that completes once the line is sent or the send has failed.</returns>
    public async ValueTask SendLineAsync(string text, string? logged = null)
    {
        ImapDiagnosticLogLines.LineSent(log, logged ?? text);
        byte[] line = Encoding.Latin1.GetBytes(text + "\r\n");
        if (await TrySendAsync(line).ConfigureAwait(false) is null)
        {
            reporting.ReportRequestHeader(line);
        }
    }

    /// <summary>
    /// Sends <paramref name="bytes" /> as they are, with no tag and no line end, reported as
    /// data sent once sent: a piece of the literal an <c>APPEND</c> uploads. A write that fails
    /// with an <see cref="IOException" /> is not reported and is exit 55 (STD-440).
    /// </summary>
    /// <param name="bytes">The bytes to send.</param>
    /// <returns>A task that completes once the bytes are sent.</returns>
    /// <exception cref="ImapSendFailedException">The write failed with an <see cref="IOException" /> (exit 55).</exception>
    public async ValueTask SendBytesAsync(ReadOnlyMemory<byte> bytes)
    {
        if (await TrySendAsync(bytes).ConfigureAwait(false) is { } failure)
        {
            throw new ImapSendFailedException(failure);
        }

        reporting.ReportDataSent(bytes.Span);
    }

    /// <summary>
    /// Reads up to and including the line completing the response tagged <see cref="Tag" />.
    /// </summary>
    /// <param name="isWanted">
    /// Whether an untagged line, starting <c>* </c>, belongs to the command waiting and is kept.
    /// </param>
    /// <param name="acceptsContinuation">
    /// Whether a continuation ends the read, as one does while <c>AUTHENTICATE</c> or
    /// <c>APPEND</c> waits:
    /// it is returned as an <see cref="ImapResponseStatus.Continuation" /> response whose one
    /// untagged entry is the continuation line.
    /// </param>
    /// <returns>
    /// The response, or <see langword="null" /> when the server closed the connection or a
    /// read failed with an <see cref="IOException" /> before it was complete.
    /// </returns>
    /// <exception cref="InvalidDataException">
    /// A line reached 65536 bytes, its literals and line end included (exit 100).
    /// </exception>
    /// <exception cref="ImapWeirdResponseException">
    /// A line held a NUL byte, or was a continuation not accepted (exit 8).
    /// </exception>
    public async ValueTask<ImapResponse?> ReadResponseAsync(Func<string, bool> isWanted, bool acceptsContinuation = false)
    {
        var untagged = new List<string>();
        while (await ReadLineAsync(0).ConfigureAwait(false) is { } line)
        {
            if (line.StartsWith(Tag + " ", StringComparison.Ordinal))
            {
                return Tagged(line, untagged);
            }

            if (line.StartsWith("* ", StringComparison.Ordinal))
            {
                if (isWanted(line) && await ReadLiteralsAsync(line).ConfigureAwait(false) is { } response)
                {
                    untagged.Add(response);
                }
            }
            else if (IsContinuation(line))
            {
                return acceptsContinuation
                    ? Continued(line)
                    : throw new ImapWeirdResponseException(ImapSessionMessages.UnexpectedContinuation);
            }
        }

        return null;
    }

    /// <summary>
    /// Whether the bytes already read and not yet taken hold another literal's opening brace,
    /// as the rest of the buffer curl checks after a listing's literal.
    /// </summary>
    public bool UnreadBytesHoldLiteral() =>
        ImapListedResponses.HoldsLiteral(Encoding.Latin1.GetString(buffer, bufferStart, bufferEnd - bufferStart));

    /// <summary>
    /// Reads up to the line completing the response tagged <see cref="Tag" /> after a <c>FETCH</c>
    /// literal was copied, as curl's final <c>FETCH</c> state does: untagged lines are skipped, and a
    /// line that is neither untagged nor the completion and holds a <c>{</c> outside quotes is
    /// more response data than the transfer took, which ends the read.
    /// </summary>
    /// <param name="ignoresContinuation">
    /// Whether a continuation line is skipped, as for a custom <c>-X</c> request, in place of being exit 8.
    /// </param>
    /// <returns>
    /// The completion, an <see cref="ImapResponseStatus.MultipleLiterals" /> response when another
    /// literal came first, or <see langword="null" /> when the server closed the connection first.
    /// </returns>
    /// <exception cref="InvalidDataException">A line reached 65536 bytes (exit 100).</exception>
    /// <exception cref="ImapWeirdResponseException">A line held a NUL byte, or was a continuation not skipped (exit 8).</exception>
    public async ValueTask<ImapResponse?> ReadFetchCompletionAsync(bool ignoresContinuation)
    {
        while (await ReadLineAsync(0).ConfigureAwait(false) is { } line)
        {
            if (line.StartsWith(Tag + " ", StringComparison.Ordinal))
            {
                return Tagged(line, []);
            }

            if (line.StartsWith("* ", StringComparison.Ordinal))
            {
                continue;
            }

            if (!ignoresContinuation && IsContinuation(line))
            {
                throw new ImapWeirdResponseException(ImapSessionMessages.UnexpectedContinuation);
            }

            if (ImapListedResponses.HoldsLiteral(line))
            {
                return new ImapResponse(ImapResponseStatus.MultipleLiterals, []);
            }
        }

        return null;
    }

    /// <summary>
    /// Reads until the first untagged line <paramref name="isWanted" /> accepts, or the line
    /// completing the response tagged <see cref="Tag" />, whichever comes first. A literal
    /// the untagged line announces is left unread for <see cref="ReadLiteralPieceAsync(long)" />,
    /// as curl leaves a <c>FETCH</c> body.
    /// </summary>
    /// <param name="isWanted">Whether an untagged line, starting <c>* </c>, is the one waited for.</param>
    /// <param name="ignoresContinuation">
    /// Whether a continuation line is skipped, as curl does while a custom <c>-X</c> request is
    /// set, in place of being exit 8.
    /// </param>
    /// <returns>
    /// An <see cref="ImapResponseStatus.Untagged" /> response whose one entry is the untagged
    /// line without its LF, or, when the response completed first, its completion with no
    /// untagged entries.
    /// </returns>
    /// <exception cref="ImapResponseMissingException">The server closed the connection first.</exception>
    /// <exception cref="InvalidDataException">A line reached 65536 bytes (exit 100).</exception>
    /// <exception cref="ImapWeirdResponseException">
    /// A line held a NUL byte, or was a continuation (exit 8).
    /// </exception>
    public async ValueTask<ImapResponse> ReadUntaggedAsync(Func<string, bool> isWanted, bool ignoresContinuation = false)
    {
        while (await ReadLineAsync(0).ConfigureAwait(false) is { } line)
        {
            if (line.StartsWith(Tag + " ", StringComparison.Ordinal))
            {
                return Tagged(line, []);
            }

            if (line.StartsWith("* ", StringComparison.Ordinal) && isWanted(line))
            {
                return new ImapResponse(ImapResponseStatus.Untagged, [line]);
            }

            if (!ignoresContinuation && IsContinuation(line))
            {
                throw new ImapWeirdResponseException(ImapSessionMessages.UnexpectedContinuation);
            }
        }

        throw new ImapResponseMissingException(LastReadFailure);
    }

    /// <summary>
    /// Reads the next bytes the server sent, at most <paramref name="maxCount" />, without
    /// looking for line ends: the next piece of a literal being streamed. Bytes already read
    /// come first; once none are left, one read of the connection takes up to
    /// <paramref name="maxCount" /> bytes (64 KiB at most), none past the literal, as curl's
    /// transfer reads a literal it has been told the size of.
    /// </summary>
    /// <param name="maxCount">The most bytes wanted; more than zero.</param>
    /// <returns>
    /// The bytes, valid until the next read on the channel; empty when the server closed the
    /// connection or a read failed with an <see cref="IOException" />.
    /// </returns>
    public async ValueTask<ReadOnlyMemory<byte>> ReadLiteralPieceAsync(long maxCount)
    {
        if (bufferStart == bufferEnd)
        {
            literalBuffer ??= new byte[LiteralReadSize];
            return literalBuffer.AsMemory(0, await TryReadAsync(literalBuffer.AsMemory(0, (int)Math.Min(maxCount, LiteralReadSize)), Timeout.InfiniteTimeSpan).ConfigureAwait(false));
        }

        int take = (int)Math.Min(maxCount, bufferEnd - bufferStart);
        var bytes = new ReadOnlyMemory<byte>(buffer, bufferStart, take);
        bufferStart += take;
        return bytes;
    }

    /// <summary>The response a line tagged <see cref="Tag" /> completes, its status logged.</summary>
    private ImapResponse Tagged(string line, IReadOnlyList<string> untagged)
    {
        ImapResponseStatus status = StatusOf(line.AsSpan(Tag.Length + 1));
        ImapDiagnosticLogLines.ResponseRead(log, Tag, status);
        return new ImapResponse(status, untagged);
    }

    /// <summary>The continuation <paramref name="line" /> is, logged without its text.</summary>
    private ImapResponse Continued(string line)
    {
        ImapDiagnosticLogLines.ResponseRead(log, "+", ImapResponseStatus.Continuation);
        return new ImapResponse(ImapResponseStatus.Continuation, [line]);
    }

    private static ImapResponseStatus StatusOf(ReadOnlySpan<char> afterTag) =>
        afterTag.StartsWith("OK", StringComparison.Ordinal) ? ImapResponseStatus.Ok
        : afterTag.StartsWith("PREAUTH", StringComparison.Ordinal) ? ImapResponseStatus.Preauth
        : ImapResponseStatus.NotOk;

    /// <summary>
    /// Whether <paramref name="line" /> (without its LF) is what curl takes for a
    /// continuation: <c>+ </c> and anything, or <c>+</c> and exactly one more character.
    /// </summary>
    private static bool IsContinuation(string line) =>
        (line.Length == 2 && line[0] == '+') || line.StartsWith("+ ", StringComparison.Ordinal);

    /// <summary>
    /// The length of the literal <paramref name="line" /> ends in, <c>{n}</c> before any
    /// CR, or <see langword="null" /> when it ends in none.
    /// </summary>
    private static int? LiteralLengthOf(string line)
    {
        ReadOnlySpan<char> text = line.AsSpan().TrimEnd('\r');
        int open = text.LastIndexOf('{');
        if (open < 0 || text[^1] != '}')
        {
            return null;
        }

        ReadOnlySpan<char> digits = text[(open + 1)..^1];
        return digits.Length is > 0 and <= MaxLiteralLengthDigits && !digits.ContainsAnyExceptInRange('0', '9')
            ? int.Parse(digits, provider: CultureInfo.InvariantCulture)
            : null;
    }

    /// <summary>
    /// Reads, while the response so far ends in a literal, the literal's bytes and the line
    /// that follows them; <see langword="null" /> when the server closed first.
    /// </summary>
    private async ValueTask<string?> ReadLiteralsAsync(string line)
    {
        var response = new StringBuilder(line);
        while (LiteralLengthOf(line) is { } length)
        {
            response.Append('\n');
            if (await ReadBytesAsync(length, response.Length).ConfigureAwait(false) is not { } literal
                || await ReadLineAsync(response.Length + literal.Length).ConfigureAwait(false) is not { } rest)
            {
                return null;
            }

            response.Append(literal).Append(rest);
            line = rest;
        }

        return response.ToString();
    }

    /// <summary>
    /// Reads a literal's <paramref name="count" /> bytes, <paramref name="lineBytes" /> of the
    /// response line already read.
    /// </summary>
    private async ValueTask<string?> ReadBytesAsync(int count, int lineBytes)
    {
        if (count > MaxLineBytes - lineBytes)
        {
            throw new InvalidDataException("An IMAP response line reached 65536 bytes.");
        }

        var literal = new byte[count];
        int read = 0;
        while (read < count)
        {
            if (bufferStart == bufferEnd && !await TryFillAsync().ConfigureAwait(false))
            {
                return null;
            }

            int take = Math.Min(count - read, bufferEnd - bufferStart);
            buffer.AsSpan(bufferStart, take).CopyTo(literal.AsSpan(read));
            bufferStart += take;
            read += take;
        }

        await ReportLiteralAsync(literal).ConfigureAwait(false);
        return Encoding.Latin1.GetString(literal);
    }

    /// <summary>
    /// Reads one line up to its LF, without the LF but with any CR before it,
    /// <paramref name="lineBytes" /> of the same response line already read.
    /// </summary>
    private async ValueTask<string?> ReadLineAsync(int lineBytes)
    {
        var line = new List<byte>();
        while (bufferStart < bufferEnd || await TryFillAsync().ConfigureAwait(false))
        {
            if (lineBytes + line.Count >= MaxLineBytes)
            {
                throw new InvalidDataException("An IMAP response line reached 65536 bytes.");
            }

            byte next = buffer[bufferStart++];
            if (next == (byte)'\n')
            {
                // curl's pingpong reader refuses the line before -v sees it.
                if (line.Contains(0))
                {
                    throw new ImapWeirdResponseException(ImapSessionMessages.NulByteInLine);
                }

                string text = Encoding.Latin1.GetString([.. line]);
                line.Add(next);
                await ReportLineAsync([.. line]).ConfigureAwait(false);
                return text;
            }

            line.Add(next);
        }

        return null;
    }

    private async ValueTask<bool> TryFillAsync()
    {
        bufferStart = 0;
        bufferEnd = await TryReadAsync(buffer, ServerResponseTimeout).ConfigureAwait(false);
        return bufferEnd > 0;
    }

    /// <summary>Reads once into <paramref name="destination" />, waiting at most <paramref name="timeout" />; 0 when the read failed with an <see cref="IOException" />.</summary>
    private async ValueTask<int> TryReadAsync(Memory<byte> destination, TimeSpan timeout)
    {
        LastReadFailure = null;
        try
        {
            return await ServerResponseRead.ReadAsync(connection, destination, timeout, TimeProvider, CancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure)
        {
            LastReadFailure = failure;
            return 0;
        }
    }

    /// <summary>Writes and flushes <paramref name="bytes" />; <see langword="null" /> when it was sent, else the <see cref="IOException" /> that stopped it.</summary>
    private async ValueTask<IOException?> TrySendAsync(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            await connection.WriteAsync(bytes, CancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(CancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (IOException failure)
        {
            return failure;
        }
    }

    /// <summary>
    /// Reports <paramref name="line" /> (up to and including its LF) as a response header and
    /// writes it to the <c>-D</c> stream, after any literal bytes still waiting to go with it.
    /// </summary>
    private async ValueTask ReportLineAsync(byte[] line)
    {
        if (unreportedLineStart.Count > 0)
        {
            unreportedLineStart.AddRange(line);
            line = [.. unreportedLineStart];
            unreportedLineStart.Clear();
        }

        reporting.ReportResponseHeader(line);
        if (dumpHeader is not null)
        {
            try
            {
                await dumpHeader.WriteAsync(line, CancellationToken).ConfigureAwait(false);
            }
            catch (IOException)
            {
                throw new ImapHeaderWriteFailedException(line.Length);
            }
        }
    }

    /// <summary>
    /// Reports a literal's <paramref name="bytes" /> as curl's line reader sees them: each run
    /// up to an LF as a response header, and what follows the last LF with the next line.
    /// </summary>
    private async ValueTask ReportLiteralAsync(byte[] bytes)
    {
        int start = 0;
        int lineFeed;
        while ((lineFeed = Array.IndexOf(bytes, (byte)'\n', start)) >= 0)
        {
            await ReportLineAsync(bytes[start..(lineFeed + 1)]).ConfigureAwait(false);
            start = lineFeed + 1;
        }

        unreportedLineStart.AddRange(bytes.AsSpan(start));
    }
}
