using System.Text;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnectorTests
{
    [TestMethod]
    public async Task ConnectAsync_WithAFirstHopOpener_AsksItForTheProxyAndRunsTheConnectOverWhatItOpens()
    {
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var tlsProvider = new AlpnRecordingTlsProvider(proxyConnection, "http/1.1");
        var connector = CreateHttp2ProxyConnector(tlsProvider, proxyHttp2: false);
        (string Host, int Port) asked = default;
        var target = new ConnectTarget("example.test", 80, UseTls: false)
        {
            Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.invalid", 3128, null),
            OpenFirstHop = (host, port, _) =>
            {
                asked = (host, port);
                return ValueTask.FromResult(ConnectResult.Connected(proxyConnection));
            },
        };

        var result = await ConnectLoggedAsync(connector, target);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(("proxy.invalid", 3128), asked);
        StringAssert.StartsWith(Encoding.Latin1.GetString(proxyConnection.Written.ToArray()), "CONNECT example.test:80 HTTP/1.1\r\n");
    }

    [TestMethod]
    public async Task ConnectAsync_WhenTheFirstHopOpenerFails_FailsWithItsResult()
    {
        var tlsProvider = new AlpnRecordingTlsProvider(new ScriptedConnection([]), "http/1.1");
        var connector = CreateHttp2ProxyConnector(tlsProvider, proxyHttp2: false);
        var target = new ConnectTarget("example.test", 80, UseTls: false)
        {
            Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.invalid", 3128, null),
            OpenFirstHop = (_, _, _) => ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntConnect, "the tunnel refused")),
        };

        var result = await ConnectLoggedAsync(connector, target);

        Assert.AreEqual((CurlExitCode.CouldntConnect, "the tunnel refused"), (result.ExitCode, result.ErrorMessage));
    }
}
