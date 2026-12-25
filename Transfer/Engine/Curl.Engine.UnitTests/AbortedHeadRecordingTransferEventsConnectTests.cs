using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>Pins STD-578: the CONNECT that asks a proxy for a tunnel is not part of <c>%{size_request}</c>.</summary>
[TestClass]
public sealed class AbortedHeadRecordingTransferEventsConnectTests
{
    [TestMethod]
    public void ReportOn_TimedOutAfterAConnectRequest_CountsNoRequestSize()
    {
        // curl 8.24.0 -m 2 -x http://<silent proxy> mqtt://h.invalid/t -w %{size_request}: 0.
        AbortedHeadRecordingTransferEvents events = new(NoTransferEvents.Instance);
        events.ReportRequestHeader(Encoding.ASCII.GetBytes("CONNECT h.invalid:1883 HTTP/1.1\r\nHost: h.invalid:1883\r\n\r\n"));

        TransferResult result = events.ReportOn(new TransferResult(CurlExitCode.OperationTimedOut, 0) { Report = new TransferReport { ConnectionCount = 1 } })!;

        Assert.AreEqual(0, result.Report!.RequestSize);
    }
}
