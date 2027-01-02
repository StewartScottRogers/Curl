namespace Curl.Mcp.Protocol.Tools;

/// <summary>A clock whose timers fire only when a test calls <see cref="FireAsync" />, so a time limit passes without waiting.</summary>
internal sealed class FiringTimeProvider : TimeProvider
{
    private readonly TaskCompletionSource<Action> _armed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The time the first timer was set to.</summary>
    public TimeSpan? DueTime { get; private set; }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        DueTime = dueTime;
        _armed.TrySetResult(() => callback(state));
        return new IdleTimer();
    }

    /// <summary>Waits until a timer is set, then fires it.</summary>
    public async Task FireAsync() => (await _armed.Task.WaitAsync(TimeSpan.FromSeconds(30)))();

    private sealed class IdleTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
