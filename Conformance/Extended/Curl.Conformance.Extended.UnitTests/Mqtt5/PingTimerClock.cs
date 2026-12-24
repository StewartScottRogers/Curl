using System.Collections.Concurrent;

namespace Curl.Conformance.Extended.UnitTests.Mqtt5;

/// <summary>
/// A clock that reads one instant and fires only the waits of <paramref name="pingInterval" />, each when the case says so,
/// so how busy the computer is decides neither when a PINGREQ goes out nor whether its PINGRESP came in time (BL-7324).
/// </summary>
/// <param name="pingInterval">The delay the client waits before each PINGREQ: half the Server Keep Alive.</param>
internal sealed class PingTimerClock(TimeSpan pingInterval) : TimeProvider
{
    private readonly ConcurrentQueue<Action> pendingWaits = [];

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => new(2026, 11, 2, 0, 0, 0, TimeSpan.Zero);

    /// <inheritdoc />
    public override long GetTimestamp() => 0;

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime == pingInterval)
        {
            pendingWaits.Enqueue(() => callback(state));
        }

        return System.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Passes curl's next ping interval as soon as curl waits for it; does nothing once <paramref name="run" /> has ended.</summary>
    /// <param name="run">The curl run.</param>
    /// <returns>A task that ends once the interval has passed.</returns>
    public async Task PassNextPingIntervalAsync(Task run)
    {
        await WaitForNextPingIntervalAsync(run);
        if (pendingWaits.TryDequeue(out Action? pass))
        {
            pass();
        }
    }

    /// <summary>Waits until curl waits for its next ping interval to pass, or <paramref name="run" /> has ended.</summary>
    /// <param name="run">The curl run.</param>
    /// <returns>A task that ends once it does.</returns>
    public async Task WaitForNextPingIntervalAsync(Task run)
    {
        while (pendingWaits.IsEmpty && !run.IsCompleted)
        {
            await Task.Delay(1);
        }
    }
}
