using Curl.Core.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>
/// Pins STD-354 (BL-6509) as curl 8.24.0 has it (BL-7522): FTP <c>-m</c> passing after the <c>150</c> but before any data
/// arrived says <c>with 0 out of 12 bytes received</c>; while <c>RETR</c> is unanswered it says <c>with 0 bytes received</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd354Tests
{
    [TestMethod]
    public void Failure_DownloadStartedButNoDataReceived_NamesTheExpectedSize()
    {
        HandFiredTimeProvider clock = new();
        using MaxTimeWatchdog watchdog = new(TimeSpan.FromSeconds(4), clock);
        ITransferProgress progress = watchdog.WatchProgress(NoTransferProgress.Instance);
        progress.ReportTransferStarted();
        progress.ReportDownloadSizeKnown(12);
        progress.ReportDownloaded(0, 12);
        clock.Advance(TimeSpan.FromSeconds(4));
        clock.Fire();

        Assert.AreEqual("Operation timed out after 4000 milliseconds with 0 out of 12 bytes received", watchdog.Failure.ErrorMessage);
    }

    [TestMethod]
    public void Failure_SizeOnlyAnnounced_DoesNotNameIt()
    {
        HandFiredTimeProvider clock = new();
        using MaxTimeWatchdog watchdog = new(TimeSpan.FromSeconds(4), clock);
        ITransferProgress progress = watchdog.WatchProgress(NoTransferProgress.Instance);
        progress.ReportTransferStarted();
        progress.ReportDownloadSizeKnown(12);
        clock.Advance(TimeSpan.FromSeconds(4));
        clock.Fire();

        Assert.AreEqual("Operation timed out after 4000 milliseconds with 0 bytes received", watchdog.Failure.ErrorMessage);
    }
}
