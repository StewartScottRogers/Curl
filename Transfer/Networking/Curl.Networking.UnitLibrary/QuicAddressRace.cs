using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Races the addresses of one QUIC connect as curl 8.24.0 does (measured, BL-7298): the first
/// address is dialled at once, the next beside it when <paramref name="delay" /> has passed since
/// the last start, or at once when no attempt is left running. The first to connect wins and the
/// others are cancelled and closed; a connect limit that passes ends the race; when every address
/// fails, the last failure is the result.
/// </summary>
/// <param name="addressCount">How many addresses there are to dial, at least one.</param>
/// <param name="delay">How long after one start the next is made beside it: <c>--happy-eyeballs-timeout-ms</c>.</param>
/// <param name="timeProvider">The clock the delay runs on.</param>
/// <param name="attemptAsync">Dials the address at the index given.</param>
internal sealed class QuicAddressRace(
    int addressCount,
    TimeSpan delay,
    TimeProvider timeProvider,
    Func<int, CancellationToken, ValueTask<MultiplexedConnectResult>> attemptAsync)
{
    private readonly List<Task<MultiplexedConnectResult>> _running = [];
    private int _started;
    private long _lastStart;

    /// <summary>Runs the race.</summary>
    /// <param name="cancellationToken">Cancels every attempt.</param>
    /// <returns>The winner's connection, or the failure that ended the race.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken" /> was cancelled.</exception>
    public async ValueTask<MultiplexedConnectResult> RunAsync(CancellationToken cancellationToken)
    {
        using var losers = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var race = FirstToEndTheRaceAsync(losers.Token);
        await ((Task)race).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await CloseLosersAsync(losers).ConfigureAwait(false);
        return await race.ConfigureAwait(false);
    }

    private async ValueTask CloseLosersAsync(CancellationTokenSource losers)
    {
        await losers.CancelAsync().ConfigureAwait(false);
        foreach (var loser in _running)
        {
            await AbandonAsync(loser).ConfigureAwait(false);
        }
    }

    // A connection or a passed connect limit ends the race at once; any other failure leaves the rest running.
    private async Task<MultiplexedConnectResult> FirstToEndTheRaceAsync(CancellationToken cancellationToken)
    {
        Start(cancellationToken);
        while (true)
        {
            if (await IsNextStartDueAsync(cancellationToken).ConfigureAwait(false))
            {
                Start(cancellationToken);
                continue;
            }

            var completed = _running.First(attempt => attempt.IsCompleted);
            _running.Remove(completed);
            var result = await completed.ConfigureAwait(false);
            if (EndsTheRace(result))
            {
                return result;
            }
        }
    }

    private bool EndsTheRace(MultiplexedConnectResult result) =>
        result.Connection is not null
        || result.ExitCode == CurlExitCode.OperationTimedOut
        || (_running.Count == 0 && _started == addressCount);

    private void Start(CancellationToken cancellationToken)
    {
        _lastStart = timeProvider.GetTimestamp();
        _running.Add(attemptAsync(_started++, cancellationToken).AsTask());
    }

    // Waits for an attempt to end or the next start to come due, and says which: an ended attempt is looked at first.
    private async ValueTask<bool> IsNextStartDueAsync(CancellationToken cancellationToken)
    {
        if (_started == addressCount)
        {
            await Task.WhenAny(_running).ConfigureAwait(false);
            return false;
        }

        if (_running.Count == 0)
        {
            return true;
        }

        var wait = delay - timeProvider.GetElapsedTime(_lastStart);
        using var waitEnd = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var due = Task.Delay(wait > TimeSpan.Zero ? wait : TimeSpan.Zero, timeProvider, waitEnd.Token);
        await Task.WhenAny(_running.Append(due)).ConfigureAwait(false);
        await waitEnd.CancelAsync().ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return !_running.Any(attempt => attempt.IsCompleted);
    }

    // A loser is closed, one that connected too late included.
    private static async ValueTask AbandonAsync(Task<MultiplexedConnectResult> loser)
    {
        try
        {
            if ((await loser.ConfigureAwait(false)).Connection is { } connection)
            {
                await connection.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Cancelled by the race's end; its handshake and channel are already disposed.
        }
    }
}
