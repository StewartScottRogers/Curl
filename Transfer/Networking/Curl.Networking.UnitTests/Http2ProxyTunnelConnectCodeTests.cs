using Curl.Http2;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-258: curl 8.23.0's <c>cf-h2-proxy.c</c> never sets <c>data->info.httpproxycode</c>, so a
/// CONNECT through an HTTP/2 proxy leaves <c>%{http_connect}</c> at <c>000</c> even when the
/// proxy answered <c>200</c>; a refused CONNECT records none either.
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    [DataRow(false, DisplayName = "plaintext target")]
    [DataRow(true, DisplayName = "TLS target")]
    public async Task ConnectAsync_ThroughAnH2ProxyThatAnswers200_RecordsNoProxyConnectResponseCode(bool useTls)
    {
        var proxyTls = new ScriptedConnection(ProxyFrames(StatusHeaders(1, "200")));
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(proxyTls, "h2"), proxyHttp2: true);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: useTls) { Proxy = HttpsProxy, PoolScheme = useTls ? "https" : null });

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0, result.ProxyConnectResponseCode);
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughAnH2ProxyThatRefusesTheConnect_RecordsNoProxyConnectResponseCode()
    {
        var proxyTls = new ScriptedConnection(ProxyFrames(StatusHeaders(1, "403", isEndStream: true)));
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(proxyTls, "h2"), proxyHttp2: true);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Proxy = HttpsProxy });

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(0, result.ProxyConnectResponseCode);
    }
}
