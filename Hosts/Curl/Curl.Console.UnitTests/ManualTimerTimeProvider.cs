namespace Curl.Console;

/// <summary>
/// A clock that moves only when a test advances it, in whole milliseconds from zero, and whose timers
/// fire only as it moves past their due time, on the test's own thread. The run under test creates timers
/// on its own threads - a <c>-Z</c> run's multi loop polls with a delay on this clock while a transfer's end
/// starts the <c>--fail-early</c> abort delay on another - so every timer is kept under one lock, and none
/// created at the same moment as another is lost (BL-6470).
/// </summary>
public sealed class ManualTimerTimeProvider : TimeProvider
{
    private readonly Lock gate = new();

    private readonly List<ManualTimer> timers = [];

    private long elapsedMilliseconds;

    /// <inheritdoc />
    public override long TimestampFrequency => 1000;

    /// <inheritdoc />
    public override long GetTimestamp()
    {
        lock (gate)
        {
            return elapsedMilliseconds;
        }
    }

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ManualTimer timer = new(this, callback, state);
        lock (gate)
        {
            timer.Change(dueTime, period);
            timers.Add(timer);
        }

        return timer;
    }

    /// <summary>Moves the clock on, firing each timer whose due time it passes, once.</summary>
    /// <param name="milliseconds">How far.</param>
    public void Advance(long milliseconds)
    {
        long now;
        ManualTimer[] snapshot;
        lock (gate)
        {
            elapsedMilliseconds += milliseconds;
            now = elapsedMilliseconds;
            snapshot = [.. timers];
        }

        foreach (ManualTimer timer in snapshot)
        {
            timer.FireIfDue(now);
        }
    }

    /// <summary>A timer of the manual clock; its period is ignored, as a one-shot timer's.</summary>
    private sealed class ManualTimer(ManualTimerTimeProvider clock, TimerCallback callback, object? state) : ITimer
    {
        private long? dueAt;

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (clock.gate)
            {
                dueAt = dueTime == Timeout.InfiniteTimeSpan ? null : clock.elapsedMilliseconds + (long)dueTime.TotalMilliseconds;
            }

            return true;
        }

        // Fires outside the clock's lock, as the callback may create or change timers of its own.
        public void FireIfDue(long now)
        {
            lock (clock.gate)
            {
                if (dueAt is not { } due || due > now)
                {
                    return;
                }

                dueAt = null;
            }

            callback(state);
        }

        public void Dispose()
        {
            lock (clock.gate)
            {
                dueAt = null;
            }
        }

        public ValueTask DisposeAsync()
        {
            Dispose();

            return ValueTask.CompletedTask;
        }
    }
}
