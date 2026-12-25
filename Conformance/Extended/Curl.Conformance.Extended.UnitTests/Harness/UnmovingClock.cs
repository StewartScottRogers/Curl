namespace Curl.Conformance.Extended.UnitTests.Harness;

/// <summary>
/// A clock that always reads one instant and fires no timer, so a run on it ends by what its server sends, however
/// slowly the computer runs the two (BL-7324). A case about a time limit needs a clock it can move instead.
/// </summary>
/// <param name="now">The instant the clock reads.</param>
internal class UnmovingClock(DateTimeOffset now) : TimeProvider
{
    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => now;

    /// <inheritdoc />
    public override long GetTimestamp() => 0;

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) => new NeverFiringTimer();

    private sealed class NeverFiringTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
