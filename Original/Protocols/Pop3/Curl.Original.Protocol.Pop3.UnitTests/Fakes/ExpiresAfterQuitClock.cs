namespace Curl.Original.Protocol.Pop3.Fakes;

/// <summary>
/// A clock on which the server response timeout passes only for a reply waited for once QUIT has been sent, so the
/// replies before it cannot time out on a busy computer (BL-7380).
/// </summary>
/// <param name="quitSent">Whether the client has sent QUIT.</param>
public sealed class ExpiresAfterQuitClock(Func<bool> quitSent) : TimeProvider
{
    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime != Timeout.InfiniteTimeSpan && quitSent())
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
