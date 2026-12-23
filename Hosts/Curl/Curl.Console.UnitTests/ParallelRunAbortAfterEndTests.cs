using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// The <c>--fail-early</c> abort timer of a <see cref="ParallelRun" /> that fires after the run has ended cancels nothing
/// and throws nothing (BL-7143).
/// </summary>
[TestClass]
public sealed class ParallelRunAbortAfterEndTests
{
    [TestMethod]
    public async Task AbortTimerCallback_AfterTheRunEnded_CancelsNothing()
    {
        var clock = new HandFiredTimeProvider();
        ParallelRun run = FailedEarly(clock);
        await run.EndAsync();

        clock.Fire();

        Assert.IsFalse(run.IsAborted);
    }

    [TestMethod]
    public void AbortTimerCallback_BeforeTheRunEnds_Aborts()
    {
        var clock = new HandFiredTimeProvider();
        ParallelRun run = FailedEarly(clock);

        clock.Fire();

        Assert.IsTrue(run.IsAborted);
    }

    private static ParallelRun FailedEarly(HandFiredTimeProvider clock)
    {
        ParallelRun run = new(3, 0, true, clock);
        run.RecordEnd(TransferResult.Failure(CurlExitCode.HttpReturnedError, "500"), endsTheRun: true, failEarly: true);
        return run;
    }

    /// <summary>A clock that moves only when told, and whose timer callbacks the test runs, even after their disposal.</summary>
    private sealed class HandFiredTimeProvider : TimeProvider
    {
        private long now;

        private readonly List<Action> callbacks = [];

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => now;

        public void Advance(TimeSpan by) => now += by.Ticks;

        public void Fire() => callbacks.ForEach(callback => callback());

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            callbacks.Add(() => callback(state));
            return new IdleTimer();
        }

        private sealed class IdleTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => false;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
