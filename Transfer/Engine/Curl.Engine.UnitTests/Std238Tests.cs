using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins STD-238: a TLS handshake <c>-m</c> ends inside a proxy's CONNECT tunnel reports the proxy's status as
/// <c>%{http_connect}</c> and never as <c>%{http_code}</c>, and counts one connection, as curl 8.21.0 reports
/// <c>[28 hc=000 cn=200 nc=1]</c> (measured, BL-6111 Notes).
/// </summary>
[TestClass]
public sealed class Std238Tests
{
    private static readonly byte[] ConnectStatusLine = Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection established\r\n");

    private static readonly TransferResult TimedOut = new(CurlExitCode.OperationTimedOut, 0, "timed out");

    [TestMethod]
    public async Task ConnectAsync_CancelledInsideATunnel_RecordsTheConnectReplyAndOneConnection()
    {
        ConnectionEndPointRecorder recorder = new();
        OperationCanceledException cancellation = new();
        cancellation.Data[ConnectResult.TcpConnectedOnCancellationKey] = ConnectResult
            .Failed(CurlExitCode.OperationTimedOut, "timed out", null, proxyConnectResponseCode: 200, proxyConnectHeaderBytes: ConnectStatusLine.Length)
            .WithTcpConnectedBeforeFailure(true);
        EndPointRecordingConnector connector = new(new CancellingConnector(cancellation), recorder);

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await connector.ConnectAsync(new ConnectTarget("127.0.0.1", 23990, true), CancellationToken.None));
        TransferReport report = recorder.ReportOn(TimedOut).Report!;

        Assert.AreEqual(200, report.ProxyConnectResponseCode);
        Assert.AreEqual(1, report.ConnectionCount);
        Assert.AreEqual(ConnectStatusLine.Length, report.HeaderSize);
    }

    [TestMethod]
    public void ReportOn_EndedInsideATunnel_ReportsNoResponseCodeButCountsTheHeadBytes()
    {
        AbortedHeadRecordingTransferEvents events = new(NoTransferEvents.Instance);
        events.ReportResponseHeader(ConnectStatusLine);

        TransferReport report = events.ReportOn(TimedOut with { Report = new TransferReport { ProxyConnectResponseCode = 200 } })!.Report!;

        Assert.AreEqual(0, report.ResponseCode);
        Assert.IsNull(report.HttpVersion);
        Assert.AreEqual(ConnectStatusLine.Length, report.HeaderSize);
    }

    [TestMethod]
    public void ReportOn_EndedOnAReusedTunnel_KeepsTheResponseCode()
    {
        AbortedHeadRecordingTransferEvents events = new(NoTransferEvents.Instance);
        events.ReportConnectionReused(new ConnectionReusedEvent { HostName = "h", Port = 80, ConnectionNumber = 0, IsProxy = true, Scheme = "http" });
        events.ReportResponseHeader(Encoding.ASCII.GetBytes("HTTP/1.1 404 Not Found\r\n"));

        TransferReport report = events.ReportOn(TimedOut with { Report = new TransferReport { ProxyConnectResponseCode = 200 } })!.Report!;

        Assert.AreEqual(404, report.ResponseCode);
    }

    private sealed class CancellingConnector(OperationCanceledException cancellation) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw cancellation;
    }
}
