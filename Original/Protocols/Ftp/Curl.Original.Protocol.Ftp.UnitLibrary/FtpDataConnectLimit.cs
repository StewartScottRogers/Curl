using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Holds one FTP data connection's connect phase - its dial, any wait for the transfer
/// command's <c>150</c>, and its TLS handshake - to <c>--connect-timeout</c>, counted from the
/// start of that data connection, as curl 8.24.0 does (commit ae993d2404, upstream test 1792):
/// it records the first connect call of each data socket and holds the blocking connect after
/// <c>DO</c> to the connect timeout from it, and a later data connection starts a new count.
/// <c>-m</c> bounds the same phase, counted from the start of the operation, as curl's
/// <c>Curl_timeleft</c> takes the nearer of the two while connecting (STD-508). Once either limit has
/// passed on the context's <see cref="TimeProvider" /> it cancels <see cref="Token" />, sets
/// <see cref="Expired" />, and the transfer ends with <see cref="Failure" />.
/// </summary>
/// <remarks>
/// The failure's text, <c>connect timeout</c>, is read from curl 8.24.0's source
/// (<c>Curl_conn_connect</c>'s <c>failf</c>) and measured for <c>-m</c> with curl 8.24.0 (STD-508).
/// <see cref="Expired" /> reads the clock, so a <c>-m</c> watchdog that cancels the transfer's own token first
/// is still reported as this phase running out.
/// </remarks>
internal sealed class FtpDataConnectLimit : IDisposable
{
    // Keeps a timer callback that runs during or after Dispose from cancelling the disposed source, which would end the
    // process (BL-7143). Held while cancelling: a continuation run inline may call Dispose on the same thread, which Lock
    // allows, and Dispose holds it only to set the flag, so nothing waits on another thread while holding it.
    private readonly Lock gate = new();

    private bool disposed;

    private readonly CancellationTokenSource source;

    private readonly ITimer timer;

    private readonly TimeProvider timeProvider;

    private readonly long connectStarted;

    private readonly TimeSpan connectLimit;

    private readonly long operationStarted;

    private readonly TimeSpan? maxTime;

    private bool timerFired;

    /// <summary>
    /// Initializes a new instance of the <see cref="FtpDataConnectLimit" /> class, counting from
    /// now, and starts its timer.
    /// </summary>
    /// <param name="context">The transfer, whose <c>--connect-timeout</c>, <c>-m</c>, clock and token it takes.</param>
    /// <param name="operationStarted">The <see cref="TimeProvider.GetTimestamp" /> the operation began at, from which <c>-m</c> counts.</param>
    internal FtpDataConnectLimit(ITransferContext context, long operationStarted)
    {
        timeProvider = context.TimeProvider;
        connectStarted = timeProvider.GetTimestamp();
        connectLimit = ConnectTimeoutOf(context);
        this.operationStarted = operationStarted;
        maxTime = context.MaxTime is { } overall && overall > TimeSpan.Zero ? overall : null;
        source = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken);
        timer = timeProvider.CreateTimer(_ => Expire(), null, TimeLeft, Timeout.InfiniteTimeSpan);
    }

    /// <summary>The <c>--connect-timeout</c> one data connection is held to: the one given, or curl's default of 300 seconds.</summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The limit.</returns>
    internal static TimeSpan ConnectTimeoutOf(ITransferContext context) =>
        context.ConnectTimeout is { } given && given > TimeSpan.Zero ? given : FtpConnectPhaseLimit.DefaultConnectTimeout;

    /// <summary>
    /// How long an active-mode transfer waits for the server's data connection, counted from the answered <c>EPRT</c> or
    /// <c>PORT</c>: the accept timeout, or <c>--connect-timeout</c> when that is shorter, as curl 8.24.0 does (measured,
    /// BL-7017).
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The limit.</returns>
    internal static TimeSpan AcceptLimitOf(ITransferContext context)
    {
        TimeSpan connectTimeout = ConnectTimeoutOf(context);
        return connectTimeout < context.FtpAcceptTimeout ? connectTimeout : context.FtpAcceptTimeout;
    }

    /// <summary>Gets the token cancelled with the transfer's, or once the limit has passed.</summary>
    internal CancellationToken Token => source.Token;

    /// <summary>
    /// Gets a value indicating whether the connect timeout, counted from this data connection's start, or <c>-m</c>,
    /// counted from the operation's, has passed.
    /// </summary>
    internal bool Expired => timerFired || TimeLeft <= TimeSpan.Zero;

    private TimeSpan TimeLeft
    {
        get
        {
            TimeSpan left = connectLimit - timeProvider.GetElapsedTime(connectStarted);
            if (maxTime is { } overall)
            {
                TimeSpan overallLeft = overall - timeProvider.GetElapsedTime(operationStarted);
                left = overallLeft < left ? overallLeft : left;
            }

            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>
    /// Gets the failure the transfer ends with once the limit has passed: exit 28 and
    /// <c>connect timeout</c>.
    /// </summary>
    /// <returns>The failure.</returns>
    internal TransferResult Failure() =>
        TransferResult.Failure(CurlExitCode.OperationTimedOut, FtpTransferMessages.DataConnectTimeout);

    /// <summary>Cancels <see cref="Token" /> without the limit having passed, so a TLS handshake no transfer used ends.</summary>
    /// <returns>A task that completes when the token's callbacks have run.</returns>
    internal Task AbandonAsync() => source.CancelAsync();

    /// <summary>Stops the timer and releases the token's source.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
        }

        timer.Dispose();
        source.Dispose();
    }

    private void Expire()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            timerFired = true;
            source.Cancel();
        }
    }
}
