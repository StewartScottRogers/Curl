using System.Net;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins STD-238: a TLS handshake that fails or times out inside an HTTP proxy's CONNECT tunnel still carries the
/// proxy's reply, the source of <c>%{http_connect}</c>, and says the proxy connection was open, which counts it in
/// <c>%{num_connects}</c>, as curl 8.21.0 and 8.22.0 report both (measured, BL-6111 Notes).
/// </summary>
[TestClass]
public sealed class TcpConnectorStd238Tests
{
    private const string ConnectReplyHead = "HTTP/1.1 200 Connection established\r\nVia: 1.1 mock\r\n\r\n";

    private static readonly IPAddress Loopback = IPAddress.Loopback;

    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    private static readonly ConnectTarget TlsThroughTunnel =
        new("127.0.0.1", 23990, UseTls: true) { Proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 23010, null) };

    [TestMethod]
    public async Task ConnectAsync_HandshakeFailingInsideATunnel_CarriesTheConnectReplyAndTheOpenConnection()
    {
        var tlsProvider = new FakeTlsProvider { FailureToReturn = ConnectResult.Failed(CurlExitCode.SslConnectError, "bad handshake") };
        var connector = new TcpConnector(new FakeDnsResolver(Loopback), Dialer(), tlsProvider, new ManualTimeProvider());

        var result = await connector.ConnectAsync(TlsThroughTunnel, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual("bad handshake", result.ErrorMessage);
        AssertCarriesTheReply(result);
        Assert.IsNotNull(result.Timings?.Connected);
    }

    [TestMethod]
    public async Task ConnectAsync_HandshakeInsideATunnelEndedByTheConnectLimit_CarriesTheConnectReplyAndTheOpenConnection()
    {
        var time = new ManualTimeProvider();
        var tlsProvider = new StallingTlsProvider { OnStalled = () => time.Advance(1006) };
        var connector = new TcpConnector(new FakeDnsResolver(Loopback), Dialer(), tlsProvider, time, connectTimeout: OneSecond);

        var result = await connector.ConnectAsync(TlsThroughTunnel, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        AssertCarriesTheReply(result);
        Assert.IsNotNull(result.Timings?.NameResolved);
    }

    [TestMethod]
    public async Task ConnectAsync_HandshakeInsideATunnelCancelledEarly_CarriesTheConnectReplyOnTheCancellation()
    {
        using var caller = new CancellationTokenSource();
        var tlsProvider = new StallingTlsProvider { OnStalled = caller.Cancel };
        var connector = new TcpConnector(new FakeDnsResolver(Loopback), Dialer(), tlsProvider, new ManualTimeProvider(), connectTimeout: OneSecond);

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await connector.ConnectAsync(TlsThroughTunnel, caller.Token));

        var carried = ConnectResult.CarriedBy(exception);
        Assert.IsNotNull(carried);
        AssertCarriesTheReply(carried);
    }

    [TestMethod]
    public async Task ConnectAsync_CancellationInsideATunnelBeforeTheHandshake_CarriesNoOpenConnection()
    {
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(ConnectReplyHead))
        {
            ExceptionOnWrite = new OperationCanceledException(),
            BytesWrittenBeforeException = 1,
        };
        var dialer = new FakeTcpDialer { DialOutcome = _ => proxyConnection };
        var connector = new TcpConnector(
            new FakeDnsResolver(Loopback), dialer, new FakeTlsProvider(), new ManualTimeProvider(), haproxyProtocol: new HaproxyProtocolHeader(null));

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await connector.ConnectAsync(TlsThroughTunnel, CancellationToken.None));

        Assert.IsNull(ConnectResult.CarriedBy(exception));
    }

    private static FakeTcpDialer Dialer() =>
        new() { DialOutcome = _ => new ScriptedConnection(Encoding.Latin1.GetBytes(ConnectReplyHead)) };

    private static void AssertCarriesTheReply(ConnectResult result)
    {
        Assert.AreEqual(200, result.ProxyConnectResponseCode);
        Assert.AreEqual(1, result.ConnectReplyHeadersStored);
        Assert.AreEqual(ConnectReplyHead.Length, result.ProxyConnectHeaderBytes);
        Assert.IsTrue(result.IsTcpConnectedBeforeFailure);
        Assert.AreEqual(new IPEndPoint(Loopback, 23010), result.RemoteEndPointBeforeFailure);
    }
}
