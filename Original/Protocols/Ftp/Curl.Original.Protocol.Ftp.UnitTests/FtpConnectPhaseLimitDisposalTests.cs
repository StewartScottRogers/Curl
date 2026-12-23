using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// A <see cref="FtpConnectPhaseLimit" /> timer callback that runs after <c>Dispose</c> cancels nothing and throws nothing (BL-7143).
/// </summary>
[TestClass]
public sealed class FtpConnectPhaseLimitDisposalTests
{
    [TestMethod]
    public void TimerCallback_AfterDispose_CancelsNothing()
    {
        var clock = new HandFiredTimeProvider();
        FtpConnectPhaseLimit limit = Limit(clock);
        CancellationToken token = limit.Token;
        limit.Dispose();
        clock.Advance(TimeSpan.FromSeconds(2));

        clock.Fire();

        Assert.IsFalse(token.IsCancellationRequested);
    }

    [TestMethod]
    public void TimerCallback_BeforeDispose_Cancels()
    {
        var clock = new HandFiredTimeProvider();
        using FtpConnectPhaseLimit limit = Limit(clock);
        clock.Advance(TimeSpan.FromSeconds(2));

        clock.Fire();

        Assert.IsTrue(limit.Token.IsCancellationRequested);
    }

    [TestMethod]
    [Timeout(60_000, CooperativeCancellation = true)]
    public void TimerCallback_WhoseCancellationDisposesTheLimitOnTheSameThread_Returns()
    {
        var clock = new HandFiredTimeProvider();
        FtpConnectPhaseLimit limit = Limit(clock);
        bool disposed = false;
        limit.Token.Register(() =>
        {
            limit.Dispose();
            disposed = true;
        });
        clock.Advance(TimeSpan.FromSeconds(2));

        clock.Fire();

        Assert.IsTrue(disposed);
    }

    private static FtpConnectPhaseLimit Limit(HandFiredTimeProvider clock) => new(
        new TransferContext
        {
            Url = CurlUrl.Parse("ftp://127.0.0.1/f"),
            Output = new MemoryStream(),
            ConnectTimeout = TimeSpan.FromSeconds(1),
            TimeProvider = clock,
        },
        clock.GetTimestamp());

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
