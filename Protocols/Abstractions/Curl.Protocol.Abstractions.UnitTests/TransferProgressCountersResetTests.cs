namespace Curl.Protocol.Abstractions;

/// <summary><see cref="ITransferProgress.ReportCountersReset" /> on a sink that draws no meter (BL-7215).</summary>
[TestClass]
public sealed class TransferProgressCountersResetTests
{
    [TestMethod]
    public void ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse()
    {
        RecordingProgress progress = new();

        ((ITransferProgress)progress).ReportCountersReset();

        Assert.IsEmpty(progress.Reports, string.Join(", ", progress.Reports));
    }

    /// <summary>Notes each report made to it; leaves <see cref="ITransferProgress.ReportCountersReset" /> to the interface.</summary>
    private sealed class RecordingProgress : ITransferProgress
    {
        public List<string> Reports { get; } = [];

        public void ReportTransferStarted() => Reports.Add(nameof(ReportTransferStarted));

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Reports.Add(nameof(ReportDownloaded));

        public void ReportUploaded(long bytesSoFar, long? expectedTotal) => Reports.Add(nameof(ReportUploaded));

        public void ReportRequestRetried() => Reports.Add(nameof(ReportRequestRetried));
    }
}
