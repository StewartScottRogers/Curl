namespace Curl.Console;

/// <summary>
/// Pins that the tests' manual clock keeps every timer created on it from many threads at once: a <c>-Z</c> run
/// creates its multi loop's poll delay and its <c>--fail-early</c> abort delay on different threads at the same
/// moment, and a lost abort delay hung
/// <see cref="CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests.RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects" />
/// on ubuntu-latest (BL-6470).
/// </summary>
[TestClass]
public sealed class ManualTimerTimeProviderTests
{
    [TestMethod]
    public void Advance_TimersCreatedOnManyThreadsAtOnce_FiresEveryOne()
    {
        const int TimerCount = 20_000;
        ManualTimerTimeProvider clock = new();
        int fired = 0;

        Parallel.For(
            0,
            TimerCount,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount) },
            _ => clock.CreateTimer(_ => Interlocked.Increment(ref fired), null, TimeSpan.FromMilliseconds(1), Timeout.InfiniteTimeSpan));
        clock.Advance(1);

        Assert.AreEqual(TimerCount, fired);
    }

    [TestMethod]
    public void Advance_PastATimerOnce_FiresItOnlyOnce()
    {
        ManualTimerTimeProvider clock = new();
        int fired = 0;
        using ITimer timer = clock.CreateTimer(_ => fired++, null, TimeSpan.FromMilliseconds(5), Timeout.InfiniteTimeSpan);

        clock.Advance(4);
        int firedBeforeDue = fired;
        clock.Advance(1);
        clock.Advance(10);

        Assert.AreEqual(0, firedBeforeDue);
        Assert.AreEqual(1, fired);
        Assert.AreEqual(15, clock.GetTimestamp());
    }

    [TestMethod]
    public void Advance_DisposedTimer_DoesNotFire()
    {
        ManualTimerTimeProvider clock = new();
        int fired = 0;
        ITimer timer = clock.CreateTimer(_ => fired++, null, TimeSpan.FromMilliseconds(1), Timeout.InfiniteTimeSpan);

        timer.Dispose();
        clock.Advance(1);

        Assert.AreEqual(0, fired);
    }
}
