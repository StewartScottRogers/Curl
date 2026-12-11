namespace Curl.Original.Protocol.Smtp.Fakes;

/// <summary>
/// A <see cref="TimeProvider" /> whose 60-second timers, the server response timeout's, fire at once and whose every
/// other timer never fires, so a test sees a server that stopped answering without waiting a minute (STD-439).
/// </summary>
public sealed class ServerResponseExpiredClock : TimeProvider
{
    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime == TimeSpan.FromSeconds(60))
        {
            ThreadPool.QueueUserWorkItem(_ => callback(state));
        }

        return new InertTimer();
    }

    private sealed class InertTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
