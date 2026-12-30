using System.Net;
using System.Net.Sockets;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Stands in for the HTTP/1.x connection of a request whose body is sent without waiting
/// for <c>100 Continue</c>: while a read of the body stays pending, as a libcurl read callback's
/// <c>CURL_READFUNC_PAUSE</c> keeps it, or while a write is held up by a server that has stopped reading
/// (<see cref="SendUnlessStoppedAsync" />, BL-7361), <see cref="ReadStatusCodeAsync" /> reads the response's
/// status line, so the writer sees a server that answered before the body was sent (upstream case 1533,
/// BL-2729). Every byte that read took is replayed before the connection is read again. Disposing
/// this does nothing: the connection it wraps belongs to the handler.
/// </summary>
/// <param name="connection">The connection the request head is written to.</param>
internal sealed class HttpEarlyResponseConnection(IConnection connection) : IConnection
{
    private byte[] received = [];

    private int receivedLength;

    private int replayed;

    private Task<int?>? statusLineRead;

    private bool endedByServer;

    // Whether a piece of the body is being written; until a write that failed has been looked into, it stays so.
    private volatile bool isWriting;

    private readonly Lock receiveGate = new();

    private Task? receiving;

    private bool isResponseBeingRead;

    private Func<Task<ReadOnlyMemory<byte>>>? earlierReads;

    private readonly TaskCompletionSource bodyFailure = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // Counts the interim heads the search for the status line has read whole and the upload has not yet had read.
    private readonly SemaphoreSlim interimHeads = new(0);

    private Task? nextInterimHead;

    private volatile int interimHeadsEnd;

    private bool servesInterimHeadsOnly;

    /// <summary>
    /// Gets or sets what reads and reports one interim head (such as <c>100 Continue</c>) that arrived while the upload is held
    /// up, reading only the bytes this holds; by default nothing, which leaves the head to the response's reader.
    /// </summary>
    internal Func<CancellationToken, ValueTask> InterimHeadArrived { get; set; } = static _ => ValueTask.CompletedTask;

    /// <summary>
    /// Gets or sets what tells whether so little of the body is left that a 401 or 407 does not stop it: the last bytes go on
    /// beside the response's reading, whose head decides whether they are sent (measured, BL-7438 Notes). By default never.
    /// </summary>
    internal Func<bool> HasLittleLeftToSend { get; set; } = static () => false;

    /// <summary>
    /// Gets or sets a value indicating whether the connection's end or reset without a final status does not stop the upload, but only the
    /// write that then fails: curl was blocked in the read of the body's source and did not see it (ADR-2021). By default it stops the upload.
    /// </summary>
    internal bool MeetsEndInWrite { get; set; }

    /// <summary>Gets the turns the upload and the reading of the response take once a response that does not stop the upload has arrived.</summary>
    internal HttpUploadTurns Turns { get; } = new();

    /// <summary>Gets a value indicating whether the server has ended the connection, as far as it has been read.</summary>
    internal bool EndedByServer => endedByServer;

    /// <summary>
    /// Has what another reader took off the connection read first. The bytes begin with a status line, whole or in part.
    /// </summary>
    /// <param name="reads">Gives the bytes the response's reader has not had, once that other reader's last read has ended.</param>
    internal void ReadOnAfter(Func<Task<ReadOnlyMemory<byte>>> reads) => earlierReads = reads;

    /// <summary>
    /// Ends the wait for more of the response with <paramref name="failure" />: the body could not be read any further, which ends
    /// curl's transfer at once, whatever the server still sends (measured, BL-7363 Notes).
    /// </summary>
    /// <param name="failure">What reading the body failed with.</param>
    internal void FailWaitForResponse(HttpTransferException failure) => bodyFailure.TrySetException(failure);

    /// <summary>Gets a value indicating whether a reset is reported as on Windows (<see cref="IsMetAsTheEnd" />).</summary>
    internal bool IsWindows { get; init; } = OperatingSystem.IsWindows();

    /// <inheritdoc />
    public bool IsSecure => connection.IsSecure;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => connection.RemoteEndPoint;

    /// <summary>
    /// Reads the response's first status line that is no interim one, once: the first call starts the read
    /// and every call gives it.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read the first call starts.</param>
    /// <returns>
    /// The status code of that line, or <see langword="null" /> when the connection ended, what was read
    /// filled the buffer, or the line is not a status line.
    /// </returns>
    internal Task<int?> ReadStatusCodeAsync(CancellationToken cancellationToken) =>
        statusLineRead ??= ReadStatusLineAsync(cancellationToken);

    /// <summary>
    /// Waits, while a write or a read of the body is held up, until that ends or the response's status is known
    /// (<see cref="ReadStatusCodeAsync" />), and has each interim head that arrives meanwhile read and reported at once, as
    /// curl 8.24.0 writes it (<see cref="InterimHeadArrived" />; measured, BL-7418 Notes).
    /// </summary>
    /// <param name="held">The write or read held up.</param>
    /// <param name="heldCancellation">Cancels <paramref name="held" />, when an interim head fails the transfer.</param>
    /// <param name="cancellationToken">Cancels the read of the response.</param>
    /// <returns>A task that completes once either has ended, however it did.</returns>
    /// <exception cref="HttpTransferException">An interim head is refused, or could not be written.</exception>
    internal async Task AwaitResponseWhileHeldAsync(Task held, CancellationTokenSource heldCancellation, CancellationToken cancellationToken)
    {
        Task<int?> statusCode = ReadStatusCodeAsync(cancellationToken);
        while (!statusCode.IsCompleted && await Task.WhenAny(held, statusCode, nextInterimHead ??= interimHeads.WaitAsync(CancellationToken.None)).ConfigureAwait(false) == nextInterimHead)
        {
            nextInterimHead = null;
            servesInterimHeadsOnly = true;
            try
            {
                await InterimHeadArrived(cancellationToken).ConfigureAwait(false);
            }
            catch (HttpTransferException)
            {
                heldCancellation.Cancel();
                throw;
            }
            finally
            {
                servesInterimHeadsOnly = false;
            }
        }
    }

    /// <summary>
    /// Writes one piece of the body. While the write is held up the response is read, and a status of 300 or
    /// above, a TLS failure or the connection's end cancels the write, as curl 8.24.0 stops sending there
    /// (measured, BL-7361 Notes), except a 401 or 407 with <see cref="HasLittleLeftToSend" />. A write that fails after the server refused the request, ended the connection or reset it
    /// stops the same way: curl reads before it writes, so the read of the response says what happened (BL-7363, BL-7384).
    /// A write that goes out at once starts no read. Any other response is handed over to its reader while the write
    /// goes on (<see cref="Turns" />, BL-7363).
    /// </summary>
    /// <param name="bytes">The piece to send.</param>
    /// <param name="keepsSendingOnError">Whether a status of 300 or above lets the body go on.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns><see langword="true" /> when the piece was written; <see langword="false" /> when sending stopped.</returns>
    /// <exception cref="HttpTransferException">The connection failed the write, or a reset counts as its failure (<see cref="ThrowIfAResetFailsTheSend" />; exit 55).</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled.</exception>
    internal async ValueTask<bool> SendUnlessStoppedAsync(ReadOnlyMemory<byte> bytes, bool keepsSendingOnError, CancellationToken cancellationToken)
    {
        if (!StopsSending(keepsSendingOnError))
        {
            isWriting = true;
            bool isSent = await WriteUnlessStoppedAsync(bytes, keepsSendingOnError, cancellationToken).ConfigureAwait(false);
            isWriting = false;
            if (isSent)
            {
                return true;
            }
        }

        ThrowIfAResetFailsTheSend();
        return false;
    }

    /// <summary>
    /// Fails the send when the server's reset, met over TLS on Windows with nothing received, is what stopped a piece: curl 8.23.0's
    /// Schannel build meets such a reset in its write, exit 55, also when its server stopped reading, where Curl's pending read
    /// meets it first (measured, BL-7643 Notes). Without TLS, off Windows, or with the reset met elsewhere, the response's reader
    /// reports it.
    /// </summary>
    /// <exception cref="HttpTransferException">The reset is the send's failure (exit 55).</exception>
    private void ThrowIfAResetFailsTheSend()
    {
        if (IsWindows && IsSecure && receivedLength == 0 && SocketFailureOfTheRead is { } failure)
        {
            // Worded as on Windows from the flag, not from the process's platform, so the rule reads the same wherever it is tested.
            throw HttpTransferException.Failf(CurlExitCode.SendError, CurlSocketErrorText.SendFailure(failure, IsWindows)!);
        }
    }

    /// <summary>
    /// Gets the failed read of the response when a socket error failed it, also one the TLS connection worded as curl words that
    /// read (<see cref="MissingCloseNotifyException.ReadFailure" />, as after a certificate request); otherwise <see langword="null" />.
    /// </summary>
    private IOException? SocketFailureOfTheRead
    {
        get
        {
            Exception? failed = statusLineRead!.Exception?.InnerException;
            IOException? read = failed is MissingCloseNotifyException worded ? worded.ReadFailure : failed as IOException;
            return read is not null && CurlSocketErrorText.SendFailure(read, isWindows: true) is not null ? read : null;
        }
    }

    /// <summary>Writes one piece of the body as <see cref="SendUnlessStoppedAsync" /> says, once nothing has stopped the upload before it.</summary>
    private async ValueTask<bool> WriteUnlessStoppedAsync(ReadOnlyMemory<byte> bytes, bool keepsSendingOnError, CancellationToken cancellationToken)
    {
        using CancellationTokenSource sending = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task sent = StartWriteAsync(bytes, sending.Token);
        await FollowResponseWhileHeldAsync(sent, sending, keepsSendingOnError, cancellationToken).ConfigureAwait(false);
        try
        {
            await Turns.AwaitOutOfTurnAsync(sent).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (IOException failure) when (Turns.AreTaken)
        {
            throw HttpConnectionSend.SendFailed(failure);
        }
        catch (IOException failure)
        {
            return await IsStoppedAfterFailedWriteAsync(keepsSendingOnError, cancellationToken).ConfigureAwait(false)
                ? false
                : throw FailedWrite(failure);
        }
    }

    /// <summary>
    /// Waits <paramref name="delay" /> before the next piece of a body sent at a limited rate, and reads the response meanwhile as
    /// <see cref="SendUnlessStoppedAsync" /> does while a write is held up: curl 8.24.0 polls the socket for reading while
    /// <c>--limit-rate</c> holds the send, and stops at the same answers (measured, BL-7435 Notes).
    /// </summary>
    /// <param name="delay">How long the rate holds the next piece.</param>
    /// <param name="timeProvider">The clock to wait on.</param>
    /// <param name="keepsSendingOnError">Whether a status of 300 or above lets the body go on.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns><see langword="true" /> once the piece may go out; <see langword="false" /> as soon as sending stopped.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled.</exception>
    internal async ValueTask<bool> DelayUnlessStoppedAsync(TimeSpan delay, TimeProvider timeProvider, bool keepsSendingOnError, CancellationToken cancellationToken)
    {
        using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task delayed = Task.Delay(delay, timeProvider, waiting.Token);
        await FollowResponseWhileHeldAsync(delayed, waiting, keepsSendingOnError, cancellationToken).ConfigureAwait(false);
        if (StopsSending(keepsSendingOnError))
        {
            return false;
        }

        await Turns.AwaitOutOfTurnAsync(delayed).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Waits for a read of the body's source that is not over yet, until it ends, the response arrives or the server ends the
    /// connection. A response that neither refuses the request nor is a <c>101</c> is handed over to its reader while the read
    /// goes on, as curl 8.24.0 delivers it before the source gives more (measured, BL-7435 Notes).
    /// </summary>
    /// <param name="read">The read of the source.</param>
    /// <param name="reading">Cancels <paramref name="read" />, when an interim head fails the transfer.</param>
    /// <param name="cancellationToken">Cancels the read of the response.</param>
    /// <returns><see langword="true" /> when a status of 300 or above, or the connection's end, came before the read ended.</returns>
    internal async ValueTask<bool> IsStoppedWhileReadingAsync(Task read, CancellationTokenSource reading, CancellationToken cancellationToken)
    {
        if (Turns.AreTaken)
        {
            return false;
        }

        await AwaitResponseWhileHeldAsync(read, reading, cancellationToken).ConfigureAwait(false);
        if (IsRefused || StopsSending(keepsSendingOnError: true))
        {
            return !read.IsCompleted;
        }

        HandOverIfAnswered(read, keepsSendingOnError: true);
        return false;
    }

    /// <summary>
    /// Reads the response while <paramref name="held" />, a write or a wait, is not over: what stops the upload cancels it, and any
    /// other response is handed over to its reader. Does nothing once <paramref name="held" /> is over or the response is being read.
    /// </summary>
    private async ValueTask FollowResponseWhileHeldAsync(Task held, CancellationTokenSource heldCancellation, bool keepsSendingOnError, CancellationToken cancellationToken)
    {
        if (held.IsCompleted || Turns.AreTaken)
        {
            return;
        }

        await AwaitResponseWhileHeldAsync(held, heldCancellation, cancellationToken).ConfigureAwait(false);
        await CancelIfStoppedAsync(held, heldCancellation, keepsSendingOnError).ConfigureAwait(false);
        HandOverIfAnswered(held, keepsSendingOnError);
    }

    /// <summary>
    /// Gives what a failed write that the response does not explain ends with. A response that has arrived is still read
    /// and delivered before the failure, as when it arrives before the write fails.
    /// </summary>
    private HttpTransferException FailedWrite(IOException failure)
    {
        if (HasAnswer)
        {
            Turns.HandOver();
        }

        return HttpConnectionSend.SendFailed(failure);
    }

    /// <summary>Starts a write, giving a failure to start as the task's own.</summary>
    private async Task StartWriteAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken) =>
        await connection.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);

    /// <summary>Cancels a write still under way once the response, or its end, stops the upload.</summary>
    private async ValueTask CancelIfStoppedAsync(Task sent, CancellationTokenSource sending, bool keepsSendingOnError)
    {
        if (!sent.IsCompleted && StopsSending(keepsSendingOnError))
        {
            await sending.CancelAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Has the response read while a write still under way goes on, when what arrived neither stops the upload nor is a
    /// <c>101</c>, whose protocol the connection itself may switch to.
    /// </summary>
    private void HandOverIfAnswered(Task sent, bool keepsSendingOnError)
    {
        if (!sent.IsCompleted && !Turns.AreTaken && HasAnswer && !StopsSending(keepsSendingOnError))
        {
            Turns.HandOver();
        }
    }

    /// <summary>Whether a line that ends the search for a status has arrived and is no <c>101</c>.</summary>
    private bool HasAnswer => statusLineRead is { IsCompletedSuccessfully: true, Result: not 101 } && !IsEndUnseen;

    /// <summary>
    /// Tells, once a write has failed, whether the response, or its absence, is what the transfer ends with: curl reads
    /// before it writes, so it delivers a refusal, or reports the read that met the reset, rather than the write that
    /// failed after it, also when that write fails at once and over TLS (measured, BL-7361, BL-7363 and BL-7384 Notes).
    /// </summary>
    private async ValueTask<bool> IsStoppedAfterFailedWriteAsync(bool keepsSendingOnError, CancellationToken cancellationToken)
    {
        await Task.WhenAny(ReadStatusCodeAsync(cancellationToken)).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return !IsSendFailureLeftStanding && StopsSending(keepsSendingOnError);
    }

    /// <summary>Whether the read after the failed write found only the reset that failed it, so the write's failure is the transfer's (BL-7638).</summary>
    private bool IsSendFailureLeftStanding => statusLineRead!.Exception?.InnerException is RequestMetResetException;

    /// <summary>
    /// Whether nothing more of the body is sent: a status of 300 or above has arrived, unless
    /// <paramref name="keepsSendingOnError" />, or nothing sent from here on can be answered.
    /// </summary>
    private bool StopsSending(bool keepsSendingOnError) =>
        (HasEnded && !IsEndUnseen) || (!keepsSendingOnError && IsRefused);

    /// <summary>Whether the connection has ended or failed a read.</summary>
    private bool HasEnded => endedByServer || IsReadFailed;

    /// <summary>Whether the connection has ended without a final status while curl did not look at it (<see cref="MeetsEndInWrite" />).</summary>
    internal bool IsEndUnseen => MeetsEndInWrite && HasEnded && StatusReceived is null;

    /// <summary>Whether a status of 300 or above that stops the upload has arrived.</summary>
    private bool IsRefused => StatusReceived >= 300 && !IsChallengedNearTheEnd;

    /// <summary>Whether a 401 or 407 has arrived with <see cref="HasLittleLeftToSend" />.</summary>
    private bool IsChallengedNearTheEnd => StatusReceived is 401 or 407 && HasLittleLeftToSend();

    /// <summary>Gets the status that has arrived, or <see langword="null" /> while there is none.</summary>
    private int? StatusReceived => statusLineRead is { IsCompletedSuccessfully: true } read ? read.Result : null;

    /// <summary>Whether the read of the response failed, which the response's reader then reports.</summary>
    private bool IsReadFailed => statusLineRead?.Exception?.InnerException is IOException;

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (servesInterimHeadsOnly)
        {
            return Replay(buffer.Span, interimHeadsEnd);
        }

        Task? lastReceive = TakeOverFromStatusLineRead(cancellationToken);
        if (replayed == receivedLength && lastReceive is not null)
        {
            await Turns.AwaitOutOfTurnAsync(lastReceive).ConfigureAwait(false);
        }

        if (replayed == receivedLength)
        {
            return await ReadConnectionAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        return Replay(buffer.Span, receivedLength);
    }

    /// <summary>Gives the next bytes received, up to the offset <paramref name="end" />.</summary>
    private int Replay(Span<byte> buffer, int end)
    {
        int length = Math.Min(buffer.Length, end - replayed);
        received.AsSpan(replayed, length).CopyTo(buffer);
        replayed += length;
        return length;
    }

    /// <summary>Reads the connection, giving up the turn meanwhile when the upload goes on.</summary>
    private async ValueTask<int> ReadConnectionAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (!Turns.AreTaken)
        {
            return await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        return await EndReadOutOfTurnAsync(connection.ReadAsync(buffer, cancellationToken).AsTask()).ConfigureAwait(false);
    }

    /// <summary>
    /// Waits for a read of the connection, letting the upload go on meanwhile, and notes the connection's end. A body that fails
    /// ends the wait too (<see cref="FailWaitForResponse" />).
    /// </summary>
    /// <param name="reading">The read.</param>
    /// <returns>The number of bytes read.</returns>
    /// <exception cref="HttpTransferException">The body could not be read any further.</exception>
    internal async ValueTask<int> EndReadOutOfTurnAsync(Task<int> reading)
    {
        await Turns.AwaitOutOfTurnAsync(Task.WhenAny(reading, bodyFailure.Task)).ConfigureAwait(false);
        await (reading.IsCompleted ? reading : bodyFailure.Task).ConfigureAwait(false);
        int read = await reading.ConfigureAwait(false);
        endedByServer = read == 0;
        return read;
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
        connection.WriteAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => connection.FlushAsync(cancellationToken);

    /// <summary>
    /// Does nothing: the wrapped connection is disposed by whoever opened it.
    /// </summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>
    /// Leaves every further read of the connection to the response's reader, so an interim reply reaches it as it
    /// arrives (BL-7361), and gives the read the search for the status line made last, still under way or not.
    /// </summary>
    private Task? TakeOverFromStatusLineRead(CancellationToken cancellationToken)
    {
        lock (receiveGate)
        {
            isResponseBeingRead = true;
            return receiving = earlierReads is null ? receiving : ReceiveAsync(cancellationToken);
        }
    }

    /// <summary>Starts the next read into the replay buffer, or gives <see langword="null" /> once the response's reader reads the connection.</summary>
    private Task? StartReceiving(CancellationToken cancellationToken)
    {
        lock (receiveGate)
        {
            return isResponseBeingRead ? null : receiving = ReceiveAsync(cancellationToken);
        }
    }

    /// <summary>Reads into the replay buffer once, noting the connection's end.</summary>
    private async Task ReceiveAsync(CancellationToken cancellationToken)
    {
        int read = await ReceiveOrMeetEndAsync(cancellationToken).ConfigureAwait(false);
        endedByServer = read == 0;
        receivedLength += read;
    }

    /// <summary>
    /// Reads into the replay buffer, giving 0 at the connection's end and at a reset that counts as it (<see cref="IsMetAsTheEnd" />).
    /// </summary>
    private async Task<int> ReceiveOrMeetEndAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await ReadIntoReplayBufferAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure) when (IsMetAsTheEnd(failure))
        {
            return 0;
        }
    }

    /// <summary>
    /// Tells whether <paramref name="failure" /> counts as the connection's end: off Windows a reset of a connection without TLS
    /// while a piece is written. There curl 8.24.0 ends an upload held up at the reset with exit 52, and on Windows with exit 56
    /// (measured, BL-7363 Notes); while it waits for the rate or the body's source it ends with exit 56 on both (measured, BL-7435 Notes).
    /// </summary>
    private bool IsMetAsTheEnd(IOException failure) =>
        isWriting && !IsWindows && !IsSecure && failure.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionReset };

    /// <summary>
    /// Reads the connection into the replay buffer; the first time after <see cref="ReadOnAfter" /> it takes the other reader's
    /// bytes instead, if there are any.
    /// </summary>
    private async Task<int> ReadIntoReplayBufferAsync(CancellationToken cancellationToken)
    {
        if (earlierReads is { } reads)
        {
            earlierReads = null;
            received = new byte[HttpLineReader.MaximumLineLength];
            ReadOnlyMemory<byte> bytes = await reads().ConfigureAwait(false);
            if (!bytes.IsEmpty)
            {
                bytes.CopyTo(received);
                return bytes.Length;
            }
        }

        return await connection.ReadAsync(received.AsMemory(receivedLength), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads status lines until one that is no interim reply, the end of the connection, or a full buffer, and
    /// gives its status code. A <c>101</c> ends the search: what follows it is another protocol's.
    /// </summary>
    private async Task<int?> ReadStatusLineAsync(CancellationToken cancellationToken)
    {
        received = new byte[HttpLineReader.MaximumLineLength];
        int lineStart = 0;
        while (true)
        {
            int lineEnd = await ReadLineEndAsync(lineStart, cancellationToken).ConfigureAwait(false);
            int? statusCode = lineEnd == lineStart ? null : HttpContinueWaitConnection.StatusCodeOf(received.AsSpan(lineStart, lineEnd - lineStart));
            if (!IsInterim(statusCode))
            {
                return statusCode;
            }

            lineStart = await ReadHeadEndAsync(lineEnd, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Tells whether a final status is still to come after <paramref name="statusCode" />; none follows a <c>101</c>.</summary>
    private static bool IsInterim(int? statusCode) => statusCode is 100 or (>= 102 and < 200);

    /// <summary>Reads on until the empty line that ends an interim reply's head, and gives the offset after it.</summary>
    private async Task<int> ReadHeadEndAsync(int from, CancellationToken cancellationToken)
    {
        while (true)
        {
            int lineEnd = await ReadLineEndAsync(from, cancellationToken).ConfigureAwait(false);
            if (received.AsSpan(from, lineEnd - from).TrimEnd("\r\n"u8).IsEmpty)
            {
                NoteInterimHead(from, lineEnd);
                return lineEnd;
            }

            from = lineEnd;
        }
    }

    /// <summary>
    /// Tells <see cref="AwaitResponseWhileHeldAsync" /> of an interim head that ends with the line from
    /// <paramref name="lastLine" /> to <paramref name="end" />, unless that is no line: then the head was not read whole.
    /// </summary>
    private void NoteInterimHead(int lastLine, int end)
    {
        if (end > lastLine)
        {
            interimHeadsEnd = end;
            interimHeads.Release();
        }
    }

    /// <summary>
    /// Reads until a line feed at or after <paramref name="from" /> is received, and gives the offset after it, or
    /// <paramref name="from" /> itself, an empty line, when the connection ended, the buffer filled or the response's
    /// reader took over first.
    /// </summary>
    private async Task<int> ReadLineEndAsync(int from, CancellationToken cancellationToken)
    {
        int lineFeed;
        while ((lineFeed = Array.IndexOf(received, (byte)'\n', from, receivedLength - from)) < 0 && receivedLength < received.Length)
        {
            if (StartReceiving(cancellationToken) is not { } receive)
            {
                return from;
            }

            await receive.ConfigureAwait(false);
            if (endedByServer)
            {
                return from;
            }
        }

        return lineFeed < 0 ? from : lineFeed + 1;
    }
}
