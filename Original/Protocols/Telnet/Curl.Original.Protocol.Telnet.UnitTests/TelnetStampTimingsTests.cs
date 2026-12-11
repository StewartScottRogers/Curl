using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Telnet;

/// <summary>
/// Pins <see cref="TelnetProtocolHandler.StampTimings" />: a failed transfer is returned as it is, and a
/// successful one gets its timings, on a report it already had or on one made for it (BL-5390).
/// </summary>
[TestClass]
public sealed class TelnetStampTimingsTests
{
    [TestMethod]
    public void StampTimings_FailedTransfer_ReturnsTheResultUnchanged()
    {
        TransferResult failed = TransferResult.Failure(CurlExitCode.RecvError, "gone");

        TransferResult stamped = TelnetProtocolHandler.StampTimings(failed, TimeProvider.System, 1, null, 2);

        Assert.AreSame(failed, stamped);
    }

    [TestMethod]
    public void StampTimings_SuccessWithoutAReport_MakesOneWithTheBytesAsTheDownloadSizeAndTheTimings()
    {
        TransferResult stamped = TelnetProtocolHandler.StampTimings(TransferResult.Success(12), TimeProvider.System, 1, null, 2);

        Assert.AreEqual(12, stamped.Report!.DownloadSize);
        Assert.AreEqual(1, stamped.Report.Timings!.Started);
    }

    [TestMethod]
    public void StampTimings_SuccessWithAReport_KeepsTheReportAndAddsTheTimings()
    {
        TransferResult result = TransferResult.Success(12) with { Report = new TransferReport { DownloadSize = 24 } };

        TransferResult stamped = TelnetProtocolHandler.StampTimings(result, TimeProvider.System, 1, null, 2);

        Assert.AreEqual(24, stamped.Report!.DownloadSize);
        Assert.IsNotNull(stamped.Report.Timings);
    }
}
