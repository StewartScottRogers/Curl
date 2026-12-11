using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins STD-455: a redirect hop whose CONNECT the proxy refused or answered with an invalid reply reports no status
/// code, and the hop's <c>%{http_connect}</c> is the refusal's or, for an invalid reply, the earlier hop's, as curl
/// 8.23.0 prints <c>[000 407 2 1 7]</c> and <c>[000 200 2 1 8]</c> (measured).
/// </summary>
[TestClass]
public sealed class Std455Tests
{
    private static readonly IPEndPoint Proxy = new(IPAddress.Loopback, 3128);

    [TestMethod]
    public void ReportOn_RedirectHopWhoseConnectIsRefused_ReportsNoStatusAndTheRefusalsConnectStatus()
    {
        ConnectionEndPointRecorder recorder = FirstHopThroughATunnel();

        recorder.Clear(followingRedirect: true);
        RecordRefusedConnect(recorder, proxyConnectResponseCode: 407);
        TransferReport report = recorder.ReportOn(TransferResult.Failure(CurlExitCode.CouldntConnect, "refused")).Report!;

        Assert.AreEqual(0, report.ResponseCode);
        Assert.AreEqual(407, report.ProxyConnectResponseCode);
        Assert.AreEqual(Proxy, report.RemoteEndPoint);
    }

    [TestMethod]
    public void ReportOn_RedirectHopWhoseConnectReplyIsInvalid_ReportsNoStatusAndTheEarlierHopsConnectStatus()
    {
        ConnectionEndPointRecorder recorder = FirstHopThroughATunnel();

        recorder.Clear(followingRedirect: true);
        RecordRefusedConnect(recorder, proxyConnectResponseCode: 0);
        TransferReport report = recorder.ReportOn(TransferResult.Failure(CurlExitCode.WeirdServerReply, "garbage")).Report!;

        Assert.AreEqual(0, report.ResponseCode);
        Assert.AreEqual(200, report.ProxyConnectResponseCode);
    }

    private static ConnectionEndPointRecorder FirstHopThroughATunnel()
    {
        ConnectionEndPointRecorder recorder = new();
        recorder.RecordProxyConnect(ConnectResult.Connected(new ControlledConnection(), null, proxyConnectResponseCode: 200));
        recorder.Record(null, Proxy);
        recorder.ReportOn(TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 302 } });
        return recorder;
    }

    private static void RecordRefusedConnect(ConnectionEndPointRecorder recorder, int proxyConnectResponseCode)
    {
        ConnectResult refused = ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused", null, 0, proxyConnectResponseCode)
            .WithTcpConnectedBeforeFailure(true)
            .WithEndPointsBeforeFailure(null, Proxy);
        recorder.RecordFailedAfterOpening(refused.LocalEndPointBeforeFailure, refused.RemoteEndPointBeforeFailure);
        recorder.RecordProxyConnect(refused);
    }
}
