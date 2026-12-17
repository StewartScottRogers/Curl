namespace Curl.Original.Protocol.Ws.Fakes;

/// <summary>
/// A <see cref="TimeProvider" /> whose clock stands at <see cref="Now" /> and whose every timer fires at once, before CreateTimer returns,
/// moving the clock on to its due time first, so a limit passes without a real wait. It records each timer's due time.
/// </summary>
public sealed class ExpiringTimersTimeProvider : TimeProvider
{
    private long ticks;

    /// <summary>Gets the due time of every timer created, in order.</summary>
    public List<TimeSpan> DueTimes { get; } = [];

    /// <inheritdoc />
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Gets or sets the clock's reading.</summary>
    public TimeSpan Now
    {
        get => TimeSpan.FromTicks(Interlocked.Read(ref ticks));
        set => Interlocked.Exchange(ref ticks, value.Ticks);
    }

    /// <inheritdoc />
    public override long GetTimestamp() => Interlocked.Read(ref ticks);

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        DueTimes.Add(dueTime);
        Now += dueTime;
        callback(state);
        return new ExpiredTimer();
    }

    private sealed class ExpiredTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
