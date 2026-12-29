using System.ComponentModel;
using System.Diagnostics;

namespace Curl.Conformance;

/// <summary>Pins the figures <see cref="ProcessSchedulingSample"/> reads and the text it writes (BL-7535).</summary>
[TestClass]
public sealed class ProcessSchedulingSampleTests
{
    [TestMethod]
    public void ToString_WithAMeasuredShare_NamesPriorityThreadStatesAndProcessorUse()
    {
        ProcessSchedulingSample sample = new("BelowNormal", "9 Wait/UserRequest and 3 Ready", new Dictionary<int, TimeSpan> { [4] = TimeSpan.Zero }, TimeSpan.FromSeconds(10), 0.934);

        Assert.AreEqual("priority BelowNormal, threads 9 Wait/UserRequest and 3 Ready, machine processors 93 % busy since the sample before (1 processes read)", sample.ToString());
    }

    [TestMethod]
    public void ToString_OfAFirstSample_SaysProcessorUseIsNotYetMeasured()
    {
        ProcessSchedulingSample sample = new("Normal", "1 Running", new Dictionary<int, TimeSpan>(), TimeSpan.Zero, null);

        Assert.AreEqual("priority Normal, threads 1 Running, machine processors use not yet measured (0 processes read)", sample.ToString());
    }

    [TestMethod]
    public void BusyShare_CountsOnlyProcessesInBothReadings()
    {
        Dictionary<int, TimeSpan> before = new() { [1] = TimeSpan.FromSeconds(1), [2] = TimeSpan.FromSeconds(5) };
        Dictionary<int, TimeSpan> after = new() { [1] = TimeSpan.FromSeconds(3), [3] = TimeSpan.FromSeconds(9) };

        Assert.AreEqual(0.5, ProcessSchedulingSample.BusyShare(before, after, TimeSpan.FromSeconds(1), 4));
        Assert.AreEqual(0, ProcessSchedulingSample.BusyShare(before, after, TimeSpan.Zero, 4));
    }

    [TestMethod]
    public void Read_OfAFigureThePlatformRefuses_GivesTheFallback()
    {
        Assert.AreEqual("fallback", ProcessSchedulingSample.Read<string>(() => throw new Win32Exception(), "fallback"));
        Assert.AreEqual("read", ProcessSchedulingSample.Read(() => "read", "fallback"));
    }

    [TestMethod]
    public void AddProcessorTime_LeavesOutTheIdleProcessAndOneThatMayNotBeRead()
    {
        Dictionary<int, TimeSpan> times = [];

        ProcessSchedulingSample.AddProcessorTime(times, 0, () => TimeSpan.FromSeconds(9));
        ProcessSchedulingSample.AddProcessorTime(times, 4, () => throw new Win32Exception());
        ProcessSchedulingSample.AddProcessorTime(times, 7, () => TimeSpan.FromSeconds(2));

        CollectionAssert.AreEqual(new[] { 7 }, times.Keys.ToArray());
        Assert.AreEqual(TimeSpan.FromSeconds(2), times[7]);
    }

    [TestMethod]
    public void DescribeThreadState_NamesTheWaitReasonOfAWaitingThreadOnly()
    {
        Assert.AreEqual("Wait/Executive", ProcessSchedulingSample.DescribeThreadState(System.Diagnostics.ThreadState.Wait, () => ThreadWaitReason.Executive));
        Assert.AreEqual("Ready", ProcessSchedulingSample.DescribeThreadState(System.Diagnostics.ThreadState.Ready, () => throw new InvalidOperationException()));
    }

    [TestMethod]
    public void TakeNow_AfterAnEarlierSample_ReadsThisProcessAndMeasuresTheMachine()
    {
        ProcessSchedulingSample first = ProcessSchedulingSample.TakeNow(TimeSpan.Zero, before: null);
        ProcessSchedulingSample second = ProcessSchedulingSample.TakeNow(TimeSpan.FromSeconds(1), first);

        Assert.IsNull(first.MachineBusy);
        Assert.IsNotNull(second.MachineBusy);
        Assert.IsTrue(second.ProcessorTimes.ContainsKey(Environment.ProcessId));
        Assert.AreNotEqual(string.Empty, second.ThreadStates);
    }
}
