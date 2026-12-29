namespace Curl.Original.Protocol.Pop3.Fakes;

/// <summary>
/// A clock that stands still until the test advances it, and then fires every timer that has fallen due: a connect
/// timeout passes when the script says, not when a busy computer gets to it.
/// </summary>
internal sealed class HandAdvancedClock : TimeProvider
{
    private readonly List<HandTimer> timers = [];

    private long now;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => now;

    public void Advance(TimeSpan by)
    {
        now += by.Ticks;
        foreach (HandTimer timer in timers.Where(timer => timer.DueAt <= now).ToList())
        {
            timer.Fire();
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new HandTimer(this, callback, state);
        timers.Add(timer);
        timer.Change(dueTime, period);
        return timer;
    }

    private sealed class HandTimer(HandAdvancedClock clock, TimerCallback callback, object? state) : ITimer
    {
        public long? DueAt { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : clock.now + dueTime.Ticks;
            return true;
        }

        public void Fire()
        {
            DueAt = null;
            callback(state);
        }

        public void Dispose() => clock.timers.Remove(this);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
