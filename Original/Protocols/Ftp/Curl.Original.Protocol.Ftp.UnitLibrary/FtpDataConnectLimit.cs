using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Holds one FTP data connection's connect phase - its dial, any wait for the transfer
/// command's <c>150</c>, and its TLS handshake - to <c>--connect-timeout</c>, counted from the
/// start of that data connection, as curl 8.24.0 does (commit ae993d2404, upstream test 1792):
/// it records the first connect call of each data socket and holds the blocking connect after
/// <c>DO</c> to the connect timeout from it, and a later data connection starts a new count.
/// Once the limit has passed on the context's <see cref="TimeProvider" /> it cancels
/// <see cref="Token" />, sets <see cref="Expired" />, and the transfer ends with
/// <see cref="Failure" />.
/// </summary>
/// <remarks>
/// The failure's text, <c>connect timeout</c>, is read from curl 8.24.0's source
/// (<c>Curl_conn_connect</c>'s <c>failf</c>); the 8.24.0 binary was not available to measure
/// it (BL-6818 Notes).
/// </remarks>
internal sealed class FtpDataConnectLimit : IDisposable
{
    private readonly CancellationTokenSource source;

    private readonly ITimer timer;

    /// <summary>
    /// Initializes a new instance of the <see cref="FtpDataConnectLimit" /> class, counting from
    /// now, and starts its timer.
    /// </summary>
    /// <param name="context">The transfer, whose <c>--connect-timeout</c>, clock and token it takes.</param>
    internal FtpDataConnectLimit(ITransferContext context)
    {
        TimeSpan limit = context.ConnectTimeout is { } given && given > TimeSpan.Zero ? given : FtpConnectPhaseLimit.DefaultConnectTimeout;
        source = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken);
        timer = context.TimeProvider.CreateTimer(_ => Expire(), null, limit, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Gets the token cancelled with the transfer's, or once the limit has passed.</summary>
    internal CancellationToken Token => source.Token;

    /// <summary>Gets a value indicating whether the limit has passed.</summary>
    internal bool Expired { get; private set; }

    /// <summary>
    /// Gets the failure the transfer ends with once the limit has passed: exit 28 and
    /// <c>connect timeout</c>.
    /// </summary>
    /// <returns>The failure.</returns>
    internal TransferResult Failure() =>
        TransferResult.Failure(CurlExitCode.OperationTimedOut, FtpTransferMessages.DataConnectTimeout);

    /// <summary>Stops the timer and releases the token's source.</summary>
    public void Dispose()
    {
        timer.Dispose();
        source.Dispose();
    }

    private void Expire()
    {
        Expired = true;
        source.Cancel();
    }
}