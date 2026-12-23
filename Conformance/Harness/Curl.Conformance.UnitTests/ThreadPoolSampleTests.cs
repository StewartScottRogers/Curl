namespace Curl.Conformance;

/// <summary>Pins the figures <see cref="ThreadPoolSample"/> reads and the line it writes (BL-7071).</summary>
[TestClass]
public sealed class ThreadPoolSampleTests
{
    private const long Mebibyte = 1024 * 1024;

    [TestMethod]
    public void ToString_TimedSample_NamesEveryFigure()
    {
        ThreadPoolSample sample = new(TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(47.3), 5, 4, 61, 123456, TimeSpan.FromSeconds(81.5), 4, 15000 * Mebibyte, 14745 * Mebibyte);

        Assert.AreEqual(
            "at 47.3 s (due at 30 s): 5 pool threads (minimum 4), 61 work items pending, 123456 completed, 81.5 s of processor time on 4 processors, memory load 15000 MiB (high above 14745 MiB)",
            sample.ToString());
    }

    [TestMethod]
    public void ToString_SampleTakenAtTheReport_SaysSo()
    {
        ThreadPoolSample sample = new(null, TimeSpan.FromSeconds(60), 4, 4, 0, 7, TimeSpan.FromSeconds(1), 2, 0, 0);

        Assert.AreEqual(
            "at 60.0 s (when reported): 4 pool threads (minimum 4), 0 work items pending, 7 completed, 1.0 s of processor time on 2 processors, memory load 0 MiB (high above 0 MiB)",
            sample.ToString());
    }

    [TestMethod]
    public void TakeNow_KeepsItsTimesAndReadsTheProcess()
    {
        long completedBefore = ThreadPool.CompletedWorkItemCount;
        GC.Collect(0);

        ThreadPoolSample sample = ThreadPoolSample.TakeNow(TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(21));

        ThreadPool.GetMinThreads(out int minimumThreads, out _);
        Assert.AreEqual(TimeSpan.FromSeconds(20), sample.Due);
        Assert.AreEqual(TimeSpan.FromSeconds(21), sample.Taken);
        Assert.AreEqual(minimumThreads, sample.MinimumThreads);
        Assert.AreEqual(Environment.ProcessorCount, sample.Processors);
        Assert.IsGreaterThanOrEqualTo(completedBefore, sample.CompletedWorkItems);
        Assert.IsGreaterThan(TimeSpan.Zero, sample.ProcessorTime);
        Assert.IsGreaterThan(0L, sample.MemoryLoadBytes);
        Assert.IsGreaterThan(0L, sample.HighMemoryLoadBytes);
    }
}
