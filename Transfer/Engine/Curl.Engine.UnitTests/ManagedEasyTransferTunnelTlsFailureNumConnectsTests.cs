using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins STD-238 (BL-6239): a TLS handshake that fails inside an HTTP proxy's CONNECT tunnel for a scheme that is not
/// https (imaps, pop3s, smtps, ftps, ldaps, mqtts, wss) counts one connection, so <c>%{num_connects}</c> prints 1, as
/// curl 8.23.0 prints <c>[35 hc=000 cn=200 nc=1]</c> (measured through a loopback CONNECT proxy to a listener that
/// answers a handshake with garbage), and the proxy's CONNECT status stays the report's own.
/// </summary>
[TestClass]
public sealed class ManagedEasyTransferTunnelTlsFailureNumConnectsTests
{
    private static readonly ConnectTarget Target = new("127.0.0.1", 43992, true);

    private static readonly IPEndPoint Local = new(IPAddress.Loopback, 50000);

    private static readonly IPEndPoint Remote = new(IPAddress.Loopback, 43010);

    [TestMethod]
    [DataRow("imaps")]
    [DataRow("pop3s")]
    [DataRow("smtps")]
    [DataRow("ftps")]
    [DataRow("ldaps")]
    [DataRow("mqtts")]
    [DataRow("wss")]
    public async Task ExecuteAsync_HandshakeFailedInsideAConnectTunnel_CountsOneConnectionAndKeepsTheConnectStatus(string scheme)
    {
        ConnectResult failed = ConnectResult
            .Failed(CurlExitCode.SslConnectError, "TLS connect error", null, proxyConnectResponseCode: 200, proxyConnectHeaderBytes: 39)
            .WithTcpConnectedBeforeFailure(true)
            .WithEndPointsBeforeFailure(Local, Remote);
        ConnectionEndPointRecorder recorder = new();
        EndPointRecordingConnector connector = new(new FailingConnector(failed), recorder);
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler(scheme, async _ =>
            {
                await connector.ConnectAsync(Target, CancellationToken.None);
                return TransferResult.Failure(CurlExitCode.SslConnectError, "TLS connect error");
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse($"{scheme}://127.0.0.1:43992/"), Output = new MemoryStream() });

        Assert.AreEqual(1, result.Report!.ConnectionCount);
        Assert.AreEqual(200, result.Report.ProxyConnectResponseCode);
        Assert.AreEqual(0, result.Report.ResponseCode);
    }

    private sealed class FailingConnector(ConnectResult failed) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) => ValueTask.FromResult(failed);

        public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken) =>
            ValueTask.FromResult(failed);
    }
}
