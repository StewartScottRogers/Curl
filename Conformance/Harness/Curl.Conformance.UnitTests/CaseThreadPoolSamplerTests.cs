using Curl.Testing;

namespace Curl.Conformance;

/// <summary>Pins what <see cref="CaseThreadPoolSampler"/> adds to a hung case's failure, and that it needs no pool thread (BL-7071).</summary>
[TestClass]
public sealed class CaseThreadPoolSamplerTests
{
    private static readonly TimeSpan Never = TimeSpan.FromHours(1);

    // Only a guard against a hang of the sampling thread; it ends at once.
    private static readonly TimeSpan ThreadEndLimit = TimeSpan.FromSeconds(30);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void AddSamplesTo_FailureAfterTwoSamples_ListsBothThenOneTakenNow()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        using CaseThreadPoolSampler sampler = new(new ManualTimeProvider(), TimeSpan.Zero, TimeSpan.FromMilliseconds(2));
        Assert.IsTrue(sampler.SamplingThread.Join(ThreadEndLimit));

        UpstreamCaseOutcome outcome = sampler.AddSamplesTo(UpstreamCaseOutcome.Failed("the case did not finish"));

        diagnostics.Act("detail", outcome.Detail);
        string[] lines = outcome.Detail.Split('\n');
        Assert.AreEqual(UpstreamCaseOutcomeKind.Failed, outcome.Kind);
        Assert.HasCount(5, lines);
        Assert.AreEqual("the case did not finish", lines[0]);
        Assert.AreEqual("Thread pool while the case ran:", lines[1]);
        Assert.StartsWith("  at 0.0 s (due at 0 s): ", lines[2]);
        Assert.StartsWith("  at 0.0 s (due at 0.002 s): ", lines[3]);
        Assert.StartsWith("  at 0.0 s (when reported): ", lines[4]);
    }

    [TestMethod]
    public void DescribeSamples_AfterASample_NamesHowTheMachineWasSchedulingForACaseThatPassed()
    {
        using CaseThreadPoolSampler sampler = new(new ManualTimeProvider(), TimeSpan.Zero);
        Assert.IsTrue(sampler.SamplingThread.Join(ThreadEndLimit));

        string[] lines = sampler.DescribeSamples()!.Split('\n');

        Assert.HasCount(3, lines);
        Assert.Contains("priority ", lines[1]);
        Assert.Contains("use not yet measured", lines[1]);
        Assert.Contains("busy since the sample before", lines[2]);
    }

    [TestMethod]
    public void DescribeSamples_BeforeTheFirstSample_IsNull()
    {
        using CaseThreadPoolSampler sampler = new(new ManualTimeProvider(), Never);

        Assert.IsNull(sampler.DescribeSamples());
    }

    [TestMethod]
    public void AddSamplesTo_PassAfterASample_IsLeftAsItWas()
    {
        using CaseThreadPoolSampler sampler = new(new ManualTimeProvider(), TimeSpan.Zero);
        Assert.IsTrue(sampler.SamplingThread.Join(ThreadEndLimit));

        Assert.AreSame(UpstreamCaseOutcome.Passed, sampler.AddSamplesTo(UpstreamCaseOutcome.Passed));
    }

    [TestMethod]
    public void AddSamplesTo_FailureBeforeTheFirstSample_IsLeftAsItWas()
    {
        using CaseThreadPoolSampler sampler = new(new ManualTimeProvider(), Never);
        UpstreamCaseOutcome failed = UpstreamCaseOutcome.Failed("stdout differs");

        Assert.AreSame(failed, sampler.AddSamplesTo(failed));
    }

    [TestMethod]
    public void Dispose_WhileWaitingForASample_EndsTheSamplingThreadWithoutIt()
    {
        CaseThreadPoolSampler sampler = new(new ManualTimeProvider(), Never);
        UpstreamCaseOutcome failed = UpstreamCaseOutcome.Failed("stdout differs");

        sampler.Dispose();

        Assert.IsTrue(sampler.SamplingThread.Join(ThreadEndLimit));
        Assert.AreSame(failed, sampler.AddSamplesTo(failed));
    }

    // Timer callbacks run on the pool, so a sampler that used a timer or the pool would be silent exactly when the
    // pool has no thread to spare: this clock refuses to make a timer and records which kind of thread reads it.
    [TestMethod]
    public void Sampling_ReadsItsClockOnAThreadOutsideThePoolAndMakesNoTimer()
    {
        TimerlessClock clock = new();
        using CaseThreadPoolSampler sampler = new(clock, TimeSpan.Zero, TimeSpan.FromMilliseconds(2));
        clock.LetSamplingBegin(() => { });

        Assert.IsTrue(sampler.SamplingThread.Join(ThreadEndLimit));

        Assert.IsFalse(clock.WasReadOnAPoolThread);
        Assert.HasCount(5, sampler.AddSamplesTo(UpstreamCaseOutcome.Failed("hung")).Detail.Split('\n'));
    }

    [TestMethod]
    public void Dispose_BeforeADueSampleIsTaken_LeavesItOut()
    {
        TimerlessClock clock = new();
        CaseThreadPoolSampler sampler = new(clock, TimeSpan.Zero);
        UpstreamCaseOutcome failed = UpstreamCaseOutcome.Failed("stdout differs");

        clock.LetSamplingBegin(sampler.Dispose);

        Assert.IsTrue(sampler.SamplingThread.Join(ThreadEndLimit));
        Assert.AreSame(failed, sampler.AddSamplesTo(failed));
    }

    // A clock that stands still, whose first reading by the sampling thread waits for LetSamplingBegin and then runs
    // what the test gave it there, while that thread holds the sampler's gate.
    private sealed class TimerlessClock : TimeProvider
    {
        private readonly int testThread = Environment.CurrentManagedThreadId;
        private readonly TaskCompletionSource<Action> begin = new();
        private Action? onFirstReading;

        public bool WasReadOnAPoolThread { get; private set; }

        public void LetSamplingBegin(Action firstReading) => begin.SetResult(firstReading);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            throw new NotSupportedException("A timer's callback needs a pool thread.");

        public override long GetTimestamp()
        {
            if (Environment.CurrentManagedThreadId != testThread)
            {
                WasReadOnAPoolThread |= Thread.CurrentThread.IsThreadPoolThread;
                if (onFirstReading is null)
                {
                    onFirstReading = begin.Task.GetAwaiter().GetResult();
                    onFirstReading();
                }
            }

            return 0;
        }
    }
}
