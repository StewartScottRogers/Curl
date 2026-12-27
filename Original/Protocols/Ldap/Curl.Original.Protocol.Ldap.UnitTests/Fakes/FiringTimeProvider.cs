namespace Curl.Original.Protocol.Ldap.Fakes;

/// <summary>
/// A <see cref="TimeProvider" /> whose timers come due only when <see cref="Elapse" /> is called, so a wait ends without
/// any time passing. It records the due time of every timer it is asked for.
/// </summary>
public sealed class FiringTimeProvider : TimeProvider
{
    private readonly List<Timer> timers = [];

    /// <summary>Gets the due time of every timer created, in order.</summary>
    public IReadOnlyList<TimeSpan> Waits => [.. timers.Select(timer => timer.DueTime)];

    /// <summary>Fires the timer created last, unless it has been disposed.</summary>
    public void Elapse() => timers[^1].Fire();

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new Timer(callback, state, dueTime);
        timers.Add(timer);
        return timer;
    }

    private sealed class Timer(TimerCallback callback, object? state, TimeSpan dueTime) : ITimer
    {
        private bool disposed;

        public TimeSpan DueTime => dueTime;

        public void Fire()
        {
            if (!disposed)
            {
                callback(state);
            }
        }

        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose() => disposed = true;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
