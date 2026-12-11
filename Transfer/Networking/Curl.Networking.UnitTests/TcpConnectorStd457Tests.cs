using System.Net;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins STD-457: a CONNECT the proxy refuses, or answers with an invalid reply, still leaves the proxy's address for
/// <c>%{remote_ip}</c> and <c>%{remote_port}</c>, as curl 8.23.0 reports them (measured, STD-457).
/// </summary>
[TestClass]
public sealed class TcpConnectorStd457Tests
{
    private static readonly ConnectTarget ThroughTunnel =
        new("127.0.0.1", 23990, UseTls: false) { Proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 23010, null) };

    [TestMethod]
    [DataRow("HTTP/1.1 407 P\r\nProxy-Authenticate: Basic realm=\"p\"\r\nContent-Length: 0\r\n\r\n", 407)]
    [DataRow("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n", 403)]
    [DataRow("garbage line\r\n\r\n", 0)]
    public async Task ConnectAsync_TunnelThatDoesNotOpen_KeepsTheProxyEndPointForTheWriteOut(string reply, int expectedCode)
    {
        var dialer = new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection(Encoding.Latin1.GetBytes(reply)) };
        var connector = new TcpConnector(new FakeDnsResolver(IPAddress.Loopback), dialer, new FakeTlsProvider(), new ManualTimeProvider());

        var result = await connector.ConnectAsync(ThroughTunnel, CancellationToken.None);

        Assert.IsNull(result.Connection);
        Assert.AreEqual(expectedCode, result.ProxyConnectResponseCode);
        Assert.IsTrue(result.IsTcpConnectedBeforeFailure);
        Assert.AreEqual(new IPEndPoint(IPAddress.Loopback, 23010), result.RemoteEndPointBeforeFailure);
    }
}

