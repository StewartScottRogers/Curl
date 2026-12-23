using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>Pins STD-571: the watchdog keeps the body bytes reported sent, for <c>%{size_upload}</c> after a timeout.</summary>
[TestClass]
public sealed class MaxTimeWatchdogBytesSentTests
{
    [TestMethod]
    public void WatchProgress_AnUploadReport_KeepsItsCount()
    {
        using MaxTimeWatchdog watchdog = new(TimeSpan.FromHours(1), TimeProvider.System);
        ITransferProgress progress = watchdog.WatchProgress(NoTransferProgress.Instance);

        progress.ReportUploaded(65536, 1048576);

        Assert.AreEqual(65536, watchdog.BytesSent);
    }
}
