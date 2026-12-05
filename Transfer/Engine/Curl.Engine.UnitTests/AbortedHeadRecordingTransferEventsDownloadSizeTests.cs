using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// BL-6226 (STD-266): a download count the cancelled handler's report holds is the handler's own and stays, so a
/// rate-limited write cut part way by <c>-m</c> counts what was written, not what the data events had read.
/// </summary>
[TestClass]
public sealed class AbortedHeadRecordingTransferEventsDownloadSizeTests
{
    [TestMethod]
    public void ReportOn_ReportCarriesAnSmallerDownloadSizeThanTheDataEvents_KeepsTheReportsOwn()
    {
        AbortedHeadRecordingTransferEvents events = new(NoTransferEvents.Instance);
        events.ReportDataReceived(new byte[65536]);
        TransferReport carried = new() { DownloadSize = 40960 };

        TransferReport report = events.ReportOn(new TransferResult(CurlExitCode.OperationTimedOut, 40960) { Report = carried })!.Report!;

        Assert.AreEqual(40960, report.DownloadSize);
    }
}
