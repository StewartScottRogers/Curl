using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-520 (ADR-1677): a tunnel whose CONNECT carried a Negotiate value says so on its result, so the pool hands it
/// only to a transfer that may answer the proxy with Negotiate.
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    [DataRow("Negotiate dG9rZW4=", true, DisplayName = "Negotiate")]
    [DataRow("Basic dTpw", false, DisplayName = "Basic")]
    [DataRow(null, false, DisplayName = "no Proxy-Authorization")]
    public async Task ConnectAsync_ThroughAnHttp11Tunnel_SaysWhetherNegotiateOpenedIt(string? proxyAuthorization, bool withNegotiate)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var options = HttpProxyTunnelOptions.Default with { ProxyAuthSchemes = HttpAuthSchemes.Negotiate, ProxyAuthenticator = new FixedProxyAuthenticator(proxyAuthorization) };
        var connector = new TcpConnector(new FakeDnsResolver(ProxyAddress), new FakeTcpDialer { DialOutcome = _ => connection }, new FakeTlsProvider(), new ManualTimeProvider(), options);

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("opened with Negotiate", withNegotiate, result.IsProxyAuthenticatedWithNegotiate);
        Assert.AreEqual(withNegotiate, result.IsProxyAuthenticatedWithNegotiate);
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughAnH2TunnelNegotiateOpened_SaysSo()
    {
        var tlsProvider = new AlpnRecordingTlsProvider(new ScriptedConnection(ProxyFrames(StatusHeaders(1, "200"))), "h2");
        var options = HttpProxyTunnelOptions.Default with { ProxyHttp2 = true, ProxyAuthSchemes = HttpAuthSchemes.Negotiate, ProxyAuthenticator = new FixedProxyAuthenticator("Negotiate dG9rZW4=") };
        var connector = new TcpConnector(new FakeDnsResolver(ProxyAddress), new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection([]) }, tlsProvider, new ManualTimeProvider(), options);
        var proxy = HttpsProxy with { Credential = new System.Net.NetworkCredential("u", "p") };

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Proxy = proxy });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("opened with Negotiate", true, result.IsProxyAuthenticatedWithNegotiate);
        Assert.IsTrue(result.IsProxyAuthenticatedWithNegotiate);
    }

    /// <summary>Answers every request for a <c>Proxy-Authorization</c> with <paramref name="value" />.</summary>
    private sealed class FixedProxyAuthenticator(string? value) : IHttpAuthenticator
    {
        public string? CreateAuthorization(HttpAuthRequest request, IReadOnlyList<string> challenges) => value;
    }
}
