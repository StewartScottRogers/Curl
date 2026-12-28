using System.Net;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Stands in for the connection of a request that carries <c>Expect: 100-continue</c>: waits
/// up to <see cref="ContinueWait" /> for the server's first status line before the body is
/// sent, and then replays every byte that wait read before reading the connection again.
/// </summary>
/// <remarks>
/// curl 8.21.0 sends the body when <c>100 Continue</c> arrives or when the wait runs out
/// with nothing received, and leaves it unsent when any other reply arrives first (BL-175
/// Notes). When that reply is a final status over HTTP/1.x, or a final 2xx on a stream, the wait
/// keeps running while the response is read (<see cref="HoldsBody" />): curl sends the body when it runs out,
/// during a read or after the response, unless the response stops the upload first (measured,
/// CGR-067, BL-3596 and BL-5960 Notes). The read the wait started keeps running after the wait
/// runs out, so a status of 300 or above that arrives while the body is sent is seen in time to
/// stop sending it (<see cref="SendUnlessStoppedAsync" />, BL-319 and BL-395 Notes); the next
/// read waits for it. On a stream (<see cref="IsMultiplexedStream" />) the status is the response's
/// own: a <c>100</c> sends the body at once, a status of 300 or above during the wait leaves it
/// unsent (<see cref="StoppedStreamUpload" />) (curl 8.18.0's nghttp2 build, measured, BL-5970
/// Notes), and one that arrives after the wait ran out stops the body part way (measured over
/// HTTP/2, BL-5973 Notes; HTTP/3 does the same, ADR-1411). Disposing this only ends a wait still
/// holding the body: the connection it wraps belongs to the handler.
/// </remarks>
/// <param name="connection">The connection the request head was written to.</param>
internal sealed class HttpContinueWaitConnection(IConnection connection) : IConnection, IDisposable
{
    /// <summary>
    /// The longest wait a .NET timer accepts, about 49.7 days; a longer
    /// <see cref="ContinueWait" /> is waited out without a timer, as it would outlast any
    /// transfer.
    /// </summary>
    internal static readonly TimeSpan LongestTimedWait = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    /// <summary>
    /// Gets how long to wait for <c>100 Continue</c> before sending the body anyway: the
    /// <c>--expect100-timeout</c> value, or curl 8.21.0's one second
    /// (<see cref="HttpRequestOptions.DefaultContinueWait" />) when none was given.
    /// </summary>
    internal TimeSpan ContinueWait { get; init; } = HttpRequestOptions.DefaultContinueWait;

    /// <summary>
    /// Gets what <see cref="WaitForContinueAsync" /> tells <see cref="ContinueWait" /> as it starts a timed wait
    /// (one no longer than <see cref="LongestTimedWait" />), or <see langword="null" /> for nothing (BL-3864).
    /// </summary>
    internal Action<TimeSpan>? WaitBegins { get; init; }

    /// <summary>
    /// Gets what is told when the wait ends, however it ends - for a held body, when it is sent
    /// or given up - or <see langword="null" /> for nothing (BL-3864).
    /// </summary>
    internal Action? WaitEnds { get; init; }

    /// <summary>
    /// Gets a value indicating whether this stands for an HTTP/2 or HTTP/3 stream, where no body
    /// is held after a status of 300 or above.
    /// </summary>
    internal bool IsMultiplexedStream { get; init; }

    /// <summary>Gets the HTTP/2 stream this stands for, or <see langword="null" /> when it is none.</summary>
    internal Http2StreamConnection? Http2Stream { get; init; }

    /// <summary>Gets the HTTP/3 stream this stands for, or <see langword="null" /> when it is none.</summary>
    internal Http3StreamConnection? Http3Stream { get; init; }

    /// <summary>Gets or sets what sends a held body once the wait runs out; nothing by default.</summary>
    internal Func<CancellationToken, ValueTask> SendBody { get; set; } = _ => ValueTask.CompletedTask;

    /// <summary>
    /// Gets or sets the send failure of a held body, kept so the response is delivered first, as
    /// curl 8.22.0 does (BL-4909); <see langword="null" /> for none.
    /// </summary>
    internal HttpTransferException? HeldSendFailure { get; set; }

    /// <summary>
    /// Gets a value indicating whether a final status arrived during the wait and the body still
    /// waits for the wait to run out, or to be given up (<see cref="Dispose" />).
    /// </summary>
    internal bool HoldsBody => heldWaitTimer is not null;

    /// <summary>
    /// Gets or sets what reads and reports one interim head (such as <c>102 Processing</c>) the wait skipped, called as soon
    /// as its last line arrived and reading only the bytes this holds; <see langword="null" /> for nothing.
    /// </summary>
    internal Func<CancellationToken, ValueTask>? InterimHeadArrived { get; set; }

    private bool servesBufferedBytesOnly;

    private CancellationTokenSource? heldWaitTimer;

    private Task? heldWaitEnd;

    private bool sendsHeldBody;

    private HttpEarlyResponseConnection? afterWait;

    private readonly byte[] received = new byte[HttpLineReader.MaximumLineLength];

    private int receivedLength;

    private int replayed;

    private Task<bool>? statusLineRead;

    private int? firstStatusCode;

    /// <inheritdoc />
    public bool IsSecure => connection.IsSecure;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => connection.RemoteEndPoint;

    /// <summary>
    /// Waits for <c>100 Continue</c> and tells whether to send the body.
    /// </summary>
    /// <param name="timeProvider">The clock <see cref="ContinueWait" /> runs on.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>
    /// <see langword="true" /> to send the body now: the wait ran out, or the first status line
    /// received is informational; <see langword="false" /> when any other reply, or the end of
    /// the connection, came first, a final status leaving the body held (<see cref="HoldsBody" />).
    /// </returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled.</exception>
    internal async ValueTask<bool> WaitForContinueAsync(TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        TellWaitBegins();
        try
        {
            return await WaitForStatusLineOrTimeoutAsync(timeProvider, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            TellWaitEndsUnlessHolding();
        }
    }

    /// <summary>Tells <see cref="WaitEnds" />, unless the wait goes on for a held body.</summary>
    private void TellWaitEndsUnlessHolding()
    {
        if (!HoldsBody)
        {
            WaitEnds?.Invoke();
        }
    }

    /// <summary>
    /// Waits out what is left of a held body's wait, then sends the body through
    /// <see cref="SendBody" />; a status of 300 or above no longer stops it.
    /// </summary>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>A task that completes once the body has been sent, or goes on beside the response.</returns>
    /// <exception cref="OperationCanceledException">The wait or the send was cancelled.</exception>
    internal async ValueTask SendHeldBodyAsync(CancellationToken cancellationToken)
    {
        await heldWaitEnd!.ConfigureAwait(false);
        sendsHeldBody = true;
        Dispose();
        await SendBody(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends a wait still holding the body, which is then not sent unless
    /// <see cref="SendHeldBodyAsync" /> is sending it; nothing when none is held.
    /// </summary>
    public void Dispose()
    {
        if (heldWaitTimer is not { } timer)
        {
            return;
        }

        heldWaitTimer = null;
        timer.Cancel();
        timer.Dispose();
        WaitEnds?.Invoke();
    }

    /// <summary>Tells <see cref="WaitBegins" /> the wait's length, when the wait is a timed one.</summary>
    private void TellWaitBegins()
    {
        if (ContinueWait <= LongestTimedWait)
        {
            WaitBegins?.Invoke(ContinueWait);
        }
    }

    /// <summary>The wait <see cref="WaitForContinueAsync" /> makes, between telling it begins and ends.</summary>
    private async Task<bool> WaitForStatusLineOrTimeoutAsync(TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        statusLineRead = ReadStatusLineAsync(cancellationToken);
        CancellationTokenSource waitEnded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task wait = Task.Delay(ContinueWait > LongestTimedWait ? Timeout.InfiniteTimeSpan : ContinueWait, timeProvider, waitEnded.Token);
        Task first = await Task.WhenAny(statusLineRead, wait).ConfigureAwait(false);
        await HoldOrEndWaitAsync(first != wait, wait, waitEnded).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        WaitRanOut = first == wait;
        StopStreamUploadAtErrorStatusAfterTimeout();
        return WaitRanOut || (statusLineRead.IsCompletedSuccessfully && statusLineRead.Result);
    }

    /// <summary>
    /// Once the wait has run out, has the HTTP/2 or HTTP/3 stream stop its body at a status of 300
    /// or above (<see cref="Http2StreamConnection.StopsUploadAtErrorStatus" />,
    /// <see cref="Http3StreamConnection.StopsUploadAtErrorStatus" />).
    /// </summary>
    private void StopStreamUploadAtErrorStatusAfterTimeout()
    {
        if (Http2Stream is { } http2)
        {
            http2.StopsUploadAtErrorStatus = WaitRanOut;
            http2.WithholdsStoppedData = true;
        }

        if (Http3Stream is { } http3)
        {
            http3.StopsUploadAtErrorStatus = WaitRanOut;
        }
    }

    /// <summary>
    /// Keeps <paramref name="wait" /> running to hold the body when a final status over HTTP/1.x,
    /// or a final 2xx on a stream, ended the caller's wait, and otherwise cancels it.
    /// </summary>
    private async ValueTask HoldOrEndWaitAsync(bool answered, Task wait, CancellationTokenSource waitEnded)
    {
        if (answered && firstStatusCode >= 200 && !(IsMultiplexedStream && firstStatusCode >= 300))
        {
            heldWaitTimer = waitEnded;
            heldWaitEnd = wait;
            return;
        }

        await waitEnded.CancelAsync().ConfigureAwait(false);
        waitEnded.Dispose();
    }

    /// <summary>
    /// Gets a value indicating whether <see cref="WaitForContinueAsync" /> ran out of time
    /// before any status line arrived, after which curl 8.21.0 reports
    /// <see cref="HttpConnectionInfoLines.DoneWaitingForContinue" /> (measured, BL-449 Notes).
    /// </summary>
    internal bool WaitRanOut { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the first status line received, after the wait ran out,
    /// has a status of 300 or above, which stops curl 8.21.0 sending the body: a
    /// <c>417 Expectation Failed</c> (BL-319 Notes) or any other redirect or error
    /// (<c>HTTP error before end of send, stop sending</c>, BL-395 Notes). A 1xx or 2xx lets
    /// the body go on, and so does any status that held the body until the wait ran out
    /// (<see cref="SendHeldBodyAsync" />). On an HTTP/2 or HTTP/3 stream the stream itself says so
    /// (<see cref="Http2StreamConnection.IsUploadStopped" />,
    /// <see cref="Http3StreamConnection.IsUploadStopped" />).
    /// </summary>
    internal bool StopsSending => IsStreamUploadStopped ?? StopsHttp1Sending;

    /// <summary>Whether the stream this stands for stopped its upload, or <see langword="null" /> when it stands for none.</summary>
    private bool? IsStreamUploadStopped => Http2Stream?.IsUploadStopped ?? Http3Stream?.IsUploadStopped;

    /// <summary><see cref="StopsSending" /> over HTTP/1.x.</summary>
    private bool StopsHttp1Sending =>
        !IsMultiplexedStream && !sendsHeldBody && statusLineRead is { IsCompletedSuccessfully: true } && firstStatusCode >= 300;

    /// <summary>
    /// Gets a value indicating whether a status of 300 or above arrived on a stream
    /// (<see cref="IsMultiplexedStream" />) during the wait, which leaves the whole body unsent.
    /// </summary>
    internal bool StoppedStreamUpload => IsMultiplexedStream && !WaitRanOut && firstStatusCode >= 300;

    /// <summary>
    /// Gets a value indicating whether the first status line received is a 1xx one, the
    /// <c>100 Continue</c> whose head curl 8.22.0 prints before it sends the body (BL-4932).
    /// </summary>
    internal bool AnsweredWithInformational => statusLineRead is { IsCompletedSuccessfully: true, Result: true };

    /// <summary>
    /// Gets a value indicating whether the first status line received is a final 2xx, which lets
    /// the body go on: a send that then fails still delivers that response first, as curl 8.22.0
    /// does (BL-4909). Its bytes stay in this connection's replay buffer, so a reset the send
    /// causes does not lose them. An HTTP/2 or HTTP/3 stream that has received the head answers for it at once, since the body write
    /// that takes the head's frame can fail before the wait's own read of the status line has run (BL-7426, BL-7430).
    /// </summary>
    internal bool AnsweredWithFinal2xx => StreamReceivedFinal2xx || StatusLineReadFinal2xx;

    private bool StreamReceivedFinal2xx => Http2Stream is { HasReceivedFinal2xx: true } || Http3Stream is { HasReceivedFinal2xx: true };

    private bool StatusLineReadFinal2xx => statusLineRead is { IsCompletedSuccessfully: true } && firstStatusCode is >= 200 and < 300;

    /// <summary>Gets a value indicating whether the server ended the connection while the wait read it.</summary>
    internal bool EndedByServer { get; private set; }

    /// <summary>
    /// Whether the server ended the connection, or TLS failed on it, before any byte of a response: nothing sent from
    /// here on can be answered, and the read of the response reports why, as curl 8.24.0 does (measured, BL-7325 Notes).
    /// </summary>
    private bool EndedUnanswered =>
        receivedLength == 0 && (statusLineRead!.IsCompletedSuccessfully || statusLineRead.Exception?.InnerException is MissingCloseNotifyException);

    /// <summary>Whether no more of the body is sent: <see cref="StopsSending" />, or an HTTP/1.x connection that ended unanswered.</summary>
    private bool StopsWriting => StopsSending || (!IsMultiplexedStream && EndedUnanswered);

    /// <summary>
    /// Writes one piece of the body, unless a status of 300 or above arrives first or the server ends the connection
    /// unanswered: a write still under way then is cancelled, as curl 8.21.0 stops sending there
    /// (measured, BL-319 and BL-395 Notes). On a stream a write under way is left to end by
    /// itself, and counts as written (<see cref="Http2StreamConnection.IsUploadStopped" />,
    /// <see cref="Http3StreamConnection.IsUploadStopped" />).
    /// </summary>
    /// <param name="bytes">The piece to send.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>
    /// <see langword="true" /> when the piece was written; <see langword="false" /> when a
    /// status of 300 or above, or the connection's end, arrived before it was.
    /// </returns>
    /// <exception cref="HttpTransferException">The connection failed the write (exit 55).</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled.</exception>
    internal async ValueTask<bool> SendUnlessStoppedAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        if (StopsWriting)
        {
            return false;
        }

        using CancellationTokenSource sending = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task sent = HttpConnectionSend.WriteAsync(connection, bytes, sending.Token).AsTask();
        await Task.WhenAny(sent, statusLineRead!).ConfigureAwait(false);
        if (!sent.IsCompleted && !IsMultiplexedStream && StopsWriting)
        {
            await sending.CancelAsync().ConfigureAwait(false);
        }

        try
        {
            await sent.ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (afterWait is not null && !servesBufferedBytesOnly)
        {
            return await afterWait.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        if (statusLineRead is not null && !servesBufferedBytesOnly)
        {
            await statusLineRead.ConfigureAwait(false);
        }

        if (replayed == receivedLength)
        {
            return await ReadConnectionAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        int length = Math.Min(buffer.Length, NextReplayLength());
        received.AsSpan(replayed, length).CopyTo(buffer.Span);
        replayed += length;
        return length;
    }

    /// <summary>
    /// Gives how many of the bytes not yet replayed the next read may take: over HTTP/1.x only one line once a <c>100 Continue</c>
    /// has arrived, so that the reader of that head takes nothing of a final response behind it, which has to stop the upload
    /// (<see cref="ReadsOfWaitAsync" />, BL-7418).
    /// </summary>
    private int NextReplayLength()
    {
        ReadOnlySpan<byte> rest = received.AsSpan(replayed, receivedLength - replayed);
        int lineFeed = !IsMultiplexedStream && AnsweredWithInformational ? rest.IndexOf((byte)'\n') : -1;
        return lineFeed < 0 ? rest.Length : lineFeed + 1;
    }

    /// <summary>
    /// Has <paramref name="connectionAfterWait" /> read the response from here on, now that the wait is over and the body is
    /// about to be sent, and gives it what the wait has read or is reading. It goes on looking for the final status, which a
    /// <c>100 Continue</c> leaves still to come (BL-7363).
    /// </summary>
    /// <param name="connectionAfterWait">The connection that reads the response while the body is sent.</param>
    internal void ReadOnThrough(HttpEarlyResponseConnection connectionAfterWait)
    {
        connectionAfterWait.ReadOnAfter(ReadsOfWaitAsync);
        afterWait = connectionAfterWait;
    }

    /// <summary>
    /// Has <paramref name="connectionBesideUpload" /> read the rest of a response whose status arrived during the wait, now that a held
    /// body is sent beside it (BL-7363). What the wait read has been replayed by then.
    /// </summary>
    /// <param name="connectionBesideUpload">The connection that reads the response while the body is sent.</param>
    internal void ReadRestThrough(HttpEarlyResponseConnection connectionBesideUpload) => afterWait = connectionBesideUpload;

    /// <summary>
    /// Gives the bytes the wait read and has not replayed, once its last read has ended. Interim heads are replayed whole
    /// before the body is sent, so what is left begins with a status line.
    /// </summary>
    private async Task<ReadOnlyMemory<byte>> ReadsOfWaitAsync()
    {
        await statusLineRead!.ConfigureAwait(false);
        return received.AsMemory(replayed, receivedLength - replayed);
    }

    /// <summary>Reads the connection, sending a held body when its wait runs out first.</summary>
    private async ValueTask<int> ReadConnectionAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (!HoldsBody)
        {
            return await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        Task<int> read = connection.ReadAsync(buffer, cancellationToken).AsTask();
        if (await Task.WhenAny(read, heldWaitEnd!).ConfigureAwait(false) != read)
        {
            await SendHeldBodyAsync(cancellationToken).ConfigureAwait(false);
        }

        return await (afterWait?.EndReadOutOfTurnAsync(read) ?? new ValueTask<int>(read)).ConfigureAwait(false);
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
    /// Reads status lines until one that is not an ignored interim reply (<see cref="IgnoresInterim" />),
    /// the end of the connection, or a full buffer, and tells whether that status line is an
    /// informational <c>100</c> one.
    /// </summary>
    private async Task<bool> ReadStatusLineAsync(CancellationToken cancellationToken)
    {
        int statusStart = 0;
        while (true)
        {
            int lineFeed = await ReadLineEndAsync(statusStart, cancellationToken).ConfigureAwait(false);
            firstStatusCode = lineFeed >= 0 ? FirstStatusCodeOf(received.AsSpan(statusStart, lineFeed + 1 - statusStart)) : null;
            if (!IgnoresInterim(firstStatusCode))
            {
                return firstStatusCode < 200;
            }

            statusStart = await SkipInterimHeadAsync(lineFeed + 1, cancellationToken).ConfigureAwait(false);
            if (statusStart < 0)
            {
                firstStatusCode = null;
                return false;
            }

            await ReportSkippedInterimHeadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Lets <see cref="InterimHeadArrived" /> read the interim head just skipped from the replayed bytes, so it is
    /// reported as it arrives, while the wait goes on, as curl 8.23.0 prints it (STD-383, BL-6658).
    /// </summary>
    private async Task ReportSkippedInterimHeadAsync(CancellationToken cancellationToken)
    {
        if (InterimHeadArrived is not { } report)
        {
            return;
        }

        servesBufferedBytesOnly = true;
        try
        {
            await report(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            servesBufferedBytesOnly = false;
        }
    }

    /// <summary>
    /// Tells whether <paramref name="statusCode" /> is an interim reply other than <c>100</c> over
    /// HTTP/1.x (such as <c>102 Processing</c>), which curl 8.23.0 ignores: the wait goes on and
    /// the reply stays in the replayed bytes (STD-383).
    /// </summary>
    private bool IgnoresInterim(int? statusCode) => !IsMultiplexedStream && statusCode is >= 102 and < 200;

    /// <summary>
    /// Reads on until the head of an interim reply ends with an empty line, and gives the
    /// offset after it, or -1 when the connection ended or the buffer filled first.
    /// </summary>
    private async Task<int> SkipInterimHeadAsync(int from, CancellationToken cancellationToken)
    {
        while (true)
        {
            int lineFeed = await ReadLineEndAsync(from, cancellationToken).ConfigureAwait(false);
            if (lineFeed < 0)
            {
                return -1;
            }

            bool emptyLine = lineFeed == from || (lineFeed == from + 1 && received[from] == (byte)'\r');
            from = lineFeed + 1;
            if (emptyLine)
            {
                return from;
            }
        }
    }

    /// <summary>
    /// Reads until a line feed at or after <paramref name="from" /> is received, and gives its
    /// offset, or -1 when the connection ended or the buffer filled first.
    /// </summary>
    private async Task<int> ReadLineEndAsync(int from, CancellationToken cancellationToken)
    {
        int lineFeed;
        while ((lineFeed = Array.IndexOf(received, (byte)'\n', from, receivedLength - from)) < 0 && receivedLength < received.Length)
        {
            int read = await connection.ReadAsync(received.AsMemory(receivedLength), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                EndedByServer = true;
                return -1;
            }

            receivedLength += read;
        }

        return lineFeed;
    }
    /// <summary>
    /// Gives the status code of the first line received: on a stream
    /// (<see cref="IsMultiplexedStream" />) the line is the <c>HTTP/2 NNN </c> or
    /// <c>HTTP/3 NNN </c> one the stream connection writes, and otherwise it is read as
    /// <see cref="StatusCodeOf" /> reads it.
    /// </summary>
    private int? FirstStatusCodeOf(ReadOnlySpan<byte> line) =>
        IsMultiplexedStream
            ? HttpStatusLine.ParseHttp2OrHttp3(HttpLine.Split(line).Content).StatusCode
            : StatusCodeOf(line);

    /// <summary>
    /// Gives the status code of a first line received over HTTP/1.x, or <see langword="null" />
    /// when it is not a status line.
    /// </summary>
    internal static int? StatusCodeOf(ReadOnlySpan<byte> line)
    {
        try
        {
            return HttpStatusLine.Parse(HttpLine.Split(line).Content).StatusCode;
        }
        catch (HttpTransferException)
        {
            return null;
        }
    }
}
