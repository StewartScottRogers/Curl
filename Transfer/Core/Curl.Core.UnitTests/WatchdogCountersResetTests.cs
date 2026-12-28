using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>Both watchdogs' progress passes a counters reset on to the meter behind it (BL-7215).</summary>
[TestClass]
public sealed class WatchdogCountersResetTests
{
    [TestMethod]
    public void LowSpeedWatchdogProgress_CountersReset_PassesItOn()
    {
        ResetCountingProgress inner = new();
        using LowSpeedWatchdog watchdog = new(1, TimeSpan.FromSeconds(1), TimeProvider.System);

        watchdog.WatchProgress(inner).ReportCountersReset();

        Assert.AreEqual(1, inner.Resets);
    }

    [TestMethod]
    public void MaxTimeWatchdogProgress_CountersReset_PassesItOn()
    {
        ResetCountingProgress inner = new();
        using MaxTimeWatchdog watchdog = new(TimeSpan.FromMinutes(5), TimeProvider.System);

        watchdog.WatchProgress(inner).ReportCountersReset();

        Assert.AreEqual(1, inner.Resets);
    }

    private sealed class ResetCountingProgress : ITransferProgress
    {
        public int Resets { get; private set; }

        public void ReportTransferStarted() => throw new NotSupportedException();

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => throw new NotSupportedException();

        public void ReportUploaded(long bytesSoFar, long? expectedTotal) => throw new NotSupportedException();

        public void ReportCountersReset() => Resets++;
    }
}
