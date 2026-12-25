namespace Curl.Original.Protocol.Ftp.Fakes;

/// <summary>
/// A clock on which a timer of one due time fires as it is created and every other timer never fires. Its timestamp
/// never moves, so a limit counted from an earlier one is still whole.
/// </summary>
/// <param name="firesAtOnce">The due time of the timers that fire.</param>
public sealed class OneDueTimeTimeProvider(TimeSpan firesAtOnce) : TimeProvider
{
    /// <inheritdoc />
    public override long GetTimestamp() => 0;

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime == firesAtOnce)
        {
            callback(state);
        }

        return new InertTimer();
    }

    /// <summary>A timer that fires no more, whatever it is changed to.</summary>
    private sealed class InertTimer : ITimer
    {
        /// <inheritdoc />
        public bool Change(TimeSpan dueTime, TimeSpan period) => false;

        /// <inheritdoc />
        public void Dispose()
        {
        }

        /// <inheritdoc />
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
