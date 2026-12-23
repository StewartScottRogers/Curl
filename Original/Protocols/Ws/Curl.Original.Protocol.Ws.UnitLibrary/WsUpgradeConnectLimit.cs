using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Holds the wait for the upgrade reply head to <c>--connect-timeout</c> (300 seconds when not given),
/// counted from the start of the transfer, as curl 8.24.0 does: its connecting phase lasts until the
/// upgrade response has arrived (<c>websockets: extend connecting phase</c>, case 1925, measured BL-6807).
/// Passing the limit before the reply head arrives ends the transfer with exit 28 and
/// <c>Operation timed out after N milliseconds with 0 bytes received</c>; <c>-m</c> or a cancelled
/// transfer ending the wait first is left to the caller as the cancellation.
/// </summary>
internal static class WsUpgradeConnectLimit
{
    private static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(300);

    /// <summary>Reads the upgrade reply head, ending the wait at the connect timeout.</summary>
    /// <param name="connection">The connection the upgrade request was sent on.</param>
    /// <param name="context">The transfer, whose clock, connect timeout and cancellation are used.</param>
    /// <param name="transferStarted">The transfer's start, as <see cref="ITransferContext.TimeProvider" /> timestamped it.</param>
    /// <param name="received">Takes each reply line as it is read.</param>
    /// <returns>The reply head.</returns>
    /// <exception cref="WsTransferException">The connect timeout passed first (exit 28), or the reply was refused.</exception>
    /// <exception cref="OperationCanceledException">The transfer was cancelled.</exception>
    internal static async ValueTask<WsUpgradeResponse> ReadHeadAsync(IConnection connection, ITransferContext context, long transferStarted, WsReceivedReplyHeads received)
    {
        TimeProvider clock = context.TimeProvider;
        TimeSpan limit = context.ConnectTimeout is { } given && given > TimeSpan.Zero ? given : DefaultConnectTimeout;
        TimeSpan remaining = limit - clock.GetElapsedTime(transferStarted);
        using var limitPassed = new CancellationTokenSource(TimeSpan.FromTicks(Math.Max(remaining.Ticks, 0)), clock);
        using CancellationTokenSource reading = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, limitPassed.Token);
        try
        {
            // WaitAsync ends the wait at the limit even when the connection does not honour its token.
            return await WsUpgradeResponseReader.ReadAsync(connection, received, reading.Token).AsTask().WaitAsync(reading.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (limitPassed.IsCancellationRequested && !context.CancellationToken.IsCancellationRequested)
        {
            long milliseconds = (long)clock.GetElapsedTime(transferStarted).TotalMilliseconds;
            throw new WsTransferException(
                CurlExitCode.OperationTimedOut,
                string.Create(CultureInfo.InvariantCulture, $"Operation timed out after {milliseconds} milliseconds with 0 bytes received"));
        }
    }
}
