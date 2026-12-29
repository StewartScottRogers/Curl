using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7599: a CONNECT reply's status is never <c>%{http_code}</c>'s after a time limit, also when a connection was
/// already open, as an ftp transfer's control connection is while its data connection's CONNECT waits.
/// </summary>
[TestClass]
public sealed class AbortedHeadRecordingTransferEventsConnectReplyTests
{
    [TestMethod]
    [DataRow(false, 0)]
    [DataRow(true, 200)]
    public void ReportOn_TimedOutAfterAConnectReply_ReportsOnlyALaterRequestsStatus(bool sendsARequest, int expected)
    {
        AbortedHeadRecordingTransferEvents events = new(NoTransferEvents.Instance);
        events.ReportConnectionOpened(new ConnectionOpenedEvent { HostName = "h.invalid", RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 21), LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 40000), ConnectionNumber = 0 });
        events.ReportRequestHeader(Encoding.ASCII.GetBytes("CONNECT h.invalid:2222 HTTP/1.1\r\n\r\n"));
        events.ReportResponseHeader("HTTP/1.1 403 Forbidden\r\n"u8);
        if (sendsARequest)
        {
            events.ReportRequestHeader(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\n\r\n"));
            events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        }

        TransferResult result = events.ReportOn(new TransferResult(CurlExitCode.OperationTimedOut, 0))!;

        Assert.AreEqual(expected, result.Report!.ResponseCode);
    }
}
