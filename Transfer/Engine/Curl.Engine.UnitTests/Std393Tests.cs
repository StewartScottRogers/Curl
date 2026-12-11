using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins STD-393: a redirect's hop that reuses the CONNECT tunnel keeps the tunnel's status as <c>%{http_connect}</c>,
/// as curl 8.23.0 prints <c>[200 200 1]</c>, while a hop on a new connection with no CONNECT reports none.
/// </summary>
[TestClass]
public sealed class Std393Tests
{
    [TestMethod]
    public void ReportOn_RedirectHopReusesTheTunnel_KeepsTheConnectStatus()
    {
        ConnectionEndPointRecorder recorder = new();
        recorder.RecordProxyConnect(ConnectResult.Connected(new ControlledConnection(), null, proxyConnectResponseCode: 200));
        recorder.ReportOn(TransferResult.Success(0));

        recorder.Clear(followingRedirect: true);
        recorder.RecordProxyConnect(ConnectResult.Connected(new ControlledConnection(), null, isReused: true));
        int connectStatus = recorder.ReportOn(TransferResult.Success(0)).Report!.ProxyConnectResponseCode;

        Assert.AreEqual(200, connectStatus);
    }

    [TestMethod]
    public void ReportOn_RedirectHopOpensANewDirectConnection_KeepsTheEarlierHopsConnectStatus()
    {
        // curl 8.23.0 prints [200 200 ...] for a hop that goes direct after a tunnel's (STD-455); STD-393 had assumed none.
        ConnectionEndPointRecorder recorder = new();
        recorder.RecordProxyConnect(ConnectResult.Connected(new ControlledConnection(), null, proxyConnectResponseCode: 200));
        recorder.ReportOn(TransferResult.Success(0));

        recorder.Clear(followingRedirect: true);
        recorder.RecordProxyConnect(ConnectResult.Connected(new ControlledConnection(), null));

        Assert.AreEqual(200, recorder.ReportOn(TransferResult.Success(0)).Report!.ProxyConnectResponseCode);
    }
    [TestMethod]
    public void ReportOn_ReusedConnectionAfterATunnelInTheSameTransfer_KeepsTheTunnelsStatus()
    {
        ConnectionEndPointRecorder recorder = new();
        recorder.Clear(followingRedirect: true);
        recorder.RecordProxyConnect(ConnectResult.Connected(new ControlledConnection(), null, proxyConnectResponseCode: 200));
        recorder.RecordProxyConnect(ConnectResult.Connected(new ControlledConnection(), null, isReused: true));

        int connectStatus = recorder.ReportOn(TransferResult.Success(0)).Report!.ProxyConnectResponseCode;

        Assert.AreEqual(200, connectStatus);
    }

    [TestMethod]
    public void ReportOn_NewTransferAfterATunnel_ReportsNoConnectStatus()
    {
        ConnectionEndPointRecorder recorder = new();
        recorder.RecordProxyConnect(ConnectResult.Connected(new ControlledConnection(), null, proxyConnectResponseCode: 200));
        recorder.ReportOn(TransferResult.Success(0));

        recorder.Clear();
        recorder.RecordProxyConnect(ConnectResult.Connected(new ControlledConnection(), null, isReused: true));
        TransferResult result = TransferResult.Success(0);

        Assert.AreSame(result, recorder.ReportOn(result));
    }
}
