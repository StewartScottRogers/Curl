using System.Net;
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

    private readonly Lock receiveGate = new();

    private Task? receiving;

    private bool isResponseBeingRead;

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
    /// Writes one piece of the body. While the write is held up the response is read, and a status of 300 or
    /// above, a TLS failure or the connection's end cancels the write, as curl 8.24.0 stops sending there
    /// (measured, BL-7361 Notes). A write that fails after the server refused the request stops the same way.
    /// A write that goes out at once starts no read.
    /// </summary>
    /// <param name="bytes">The piece to send.</param>
    /// <param name="keepsSendingOnError">Whether a status of 300 or above lets the body go on.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns><see langword="true" /> when the piece was written; <see langword="false" /> when sending stopped.</returns>
    /// <exception cref="HttpTransferException">The connection failed the write (exit 55).</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled.</exception>
    internal async ValueTask<bool> SendUnlessStoppedAsync(ReadOnlyMemory<byte> bytes, bool keepsSendingOnError, CancellationToken cancellationToken)
    {
        if (StopsSending(keepsSendingOnError))
        {
            return false;
        }

        using CancellationTokenSource sending = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task sent = StartWriteAsync(bytes, sending.Token);
        if (!sent.IsCompleted)
        {
            await Task.WhenAny(sent, ReadStatusCodeAsync(cancellationToken)).ConfigureAwait(false);
            await CancelIfStoppedAsync(sent, sending, keepsSendingOnError).ConfigureAwait(false);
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
        catch (IOException failure)
        {
            return await IsRefusedAsync(keepsSendingOnError, cancellationToken).ConfigureAwait(false)
                ? false
                : throw await HttpConnectionSend.SendFailedOrPendingAlertAsync(this, failure, cancellationToken).ConfigureAwait(false);
        }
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
    /// Tells, once a write has failed, whether the server had refused the request: curl reads before it writes,
    /// so it delivers that response rather than report the reset that followed it (measured, BL-7361 Notes).
    /// </summary>
    private async ValueTask<bool> IsRefusedAsync(bool keepsSendingOnError, CancellationToken cancellationToken)
    {
        try
        {
            return await ReadStatusCodeAsync(cancellationToken).ConfigureAwait(false) >= 300 && !keepsSendingOnError;
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// Whether nothing more of the body is sent: a status of 300 or above has arrived, unless
    /// <paramref name="keepsSendingOnError" />, or nothing sent from here on can be answered.
    /// </summary>
    private bool StopsSending(bool keepsSendingOnError) =>
        endedByServer || IsReadFailedByTls || (!keepsSendingOnError && IsRefused);

    /// <summary>Whether a status of 300 or above has arrived.</summary>
    private bool IsRefused => statusLineRead is { IsCompletedSuccessfully: true, Result: >= 300 };

    /// <summary>Whether TLS failed on the connection; a socket's own failure is left for the write to report (ADR-0040).</summary>
    private bool IsReadFailedByTls => statusLineRead?.Exception?.InnerException is MissingCloseNotifyException;

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        Task? lastReceive = TakeOverFromStatusLineRead();
        if (replayed == receivedLength && lastReceive is not null)
        {
            await lastReceive.ConfigureAwait(false);
        }

        if (replayed == receivedLength)
        {
            return await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        int length = Math.Min(buffer.Length, receivedLength - replayed);
        received.AsSpan(replayed, length).CopyTo(buffer.Span);
        replayed += length;
        return length;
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
    private Task? TakeOverFromStatusLineRead()
    {
        lock (receiveGate)
        {
            isResponseBeingRead = true;
            return receiving;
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

    /// <summary>Reads the connection once into the replay buffer, noting its end.</summary>
    private async Task ReceiveAsync(CancellationToken cancellationToken)
    {
        int read = await connection.ReadAsync(received.AsMemory(receivedLength), cancellationToken).ConfigureAwait(false);
        endedByServer = read == 0;
        receivedLength += read;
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
                return lineEnd;
            }

            from = lineEnd;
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
