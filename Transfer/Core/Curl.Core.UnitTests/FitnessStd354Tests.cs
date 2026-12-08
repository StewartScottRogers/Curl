using Curl.Core.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>
/// Pins STD-354 (BL-6509): FTP <c>-m</c> passing after <c>SIZE</c> answered but before any data arrived says
/// <c>with 0 out of 16 bytes received</c>, as curl 8.23.0 does (<c>-C 4</c> says <c>0 out of 12</c>).
/// </summary>
[TestClass]
public sealed class FitnessStd354Tests
{
    [TestMethod]
    public void Failure_SizeAnnouncedButNoDataReceived_NamesTheExpectedSize()
    {
        HandFiredTimeProvider clock = new();
        using MaxTimeWatchdog watchdog = new(TimeSpan.FromSeconds(4), clock);
        ITransferProgress progress = watchdog.WatchProgress(NoTransferProgress.Instance);
        progress.ReportTransferStarted();
        progress.ReportDownloadSizeKnown(12);
        clock.Advance(TimeSpan.FromSeconds(4));
        clock.Fire();

        Assert.AreEqual("Operation timed out after 4000 milliseconds with 0 out of 12 bytes received", watchdog.Failure.ErrorMessage);
    }
}
