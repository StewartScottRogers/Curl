using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins how <see cref="ConnectionEndPointRecorder" /> counts the line of a CONNECT reply refused at its first line, such
/// as <c>HTTP/2 200 OK</c>: curl 8.24.0 adds it to <c>%{size_header}</c> for every scheme (measured, BL-7581).
/// </summary>
[TestClass]
public sealed class RefusedConnectReplyBytesTests
{
    [TestMethod]
    [DataRow(false, 0L, 15L, DisplayName = "a handler with no report")]
    [DataRow(true, 0L, 15L, DisplayName = "a handler that counted nothing")]
    [DataRow(true, 15L, 15L, DisplayName = "the HTTP handler, which counted the line itself")]
    public void ReportOn_ConnectReplyRefusedAtItsFirstLine_CountsTheLineOnce(bool reports, long countedByHandler, long expected)
    {
        ConnectionEndPointRecorder recorder = new();
        recorder.RecordProxyConnect(RefusedConnect());

        TransferReport report = recorder.ReportOn(Refused(reports ? new TransferReport { HeaderSize = countedByHandler } : null)).Report!;

        Assert.AreEqual(expected, report.HeaderSize);
        Assert.AreEqual(0, report.ProxyConnectResponseCode);
    }

    [TestMethod]
    public void ReportOn_HopAfterARefusedConnectReply_ForgetsTheLine()
    {
        ConnectionEndPointRecorder recorder = new();
        recorder.RecordProxyConnect(RefusedConnect());

        recorder.Clear(followingRedirect: true);

        Assert.AreEqual(0L, recorder.ReportOn(Refused(new TransferReport())).Report!.HeaderSize);
    }

    private static TransferResult Refused(TransferReport? report) =>
        TransferResult.Failure(CurlExitCode.WeirdServerReply, "Invalid response header") with { Report = report };

    private static ConnectResult RefusedConnect() =>
        ConnectResult.Failed(CurlExitCode.WeirdServerReply, "Invalid response header", null, 0, 0, proxyConnectHeaderBytes: 15);
}
