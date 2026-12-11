namespace Curl.Protocol.Abstractions;

/// <summary>
/// Reads from a control connection with curl's pingpong server response timeout on the wait
/// (STD-439): the SMTP, IMAP and POP3 control channels read replies through it.
/// </summary>
public static class ServerResponseRead
{
    /// <summary>
    /// Reads once into <paramref name="destination" />, giving up when no byte arrives within
    /// <paramref name="timeout" /> on <paramref name="timeProvider" />'s clock.
    /// </summary>
    /// <param name="connection">The connection to read.</param>
    /// <param name="destination">Where the bytes go.</param>
    /// <param name="timeout">How long to wait, or <see cref="Timeout.InfiniteTimeSpan" /> to wait as long as the transfer lasts.</param>
    /// <param name="timeProvider">The clock that times the wait.</param>
    /// <param name="cancellationToken">The transfer's own cancellation, whose firing is never reported as this timeout.</param>
    /// <returns>The number of bytes read; 0 once the server closed the connection.</returns>
    /// <exception cref="ServerResponseTimeoutException">Nothing arrived within <paramref name="timeout" />.</exception>
    public static async ValueTask<int> ReadAsync(
        IConnection connection, Memory<byte> destination, TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (timeout == Timeout.InfiniteTimeSpan)
        {
            return await connection.ReadAsync(destination, cancellationToken).ConfigureAwait(false);
        }

        using var expired = new CancellationTokenSource(timeout, timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, expired.Token);
        try
        {
            return await connection.ReadAsync(destination, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (expired.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new ServerResponseTimeoutException();
        }
    }
}
