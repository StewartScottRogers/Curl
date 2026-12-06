using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins STD-302 (BL-6434): a proxy told to withhold credential headers leaves <c>Authorization</c> and
/// <c>Cookie</c> <c>--proxy-header</c> values out of its CONNECT and CONNECT-UDP, and keeps every other one.
/// </summary>
[TestClass]
public sealed class ConnectCredentialHeaderTests
{
    private static readonly HttpProxyTunnelOptions Options = HttpProxyTunnelOptions.Default with
    {
        ProxyHeaders = ["Authorization: Bearer SECRET", "cookie : c=1", "X-Keep: 1", "no-name-at-all"],
    };

    [TestMethod]
    [DataRow(false, DisplayName = "CONNECT")]
    [DataRow(true, DisplayName = "CONNECT-UDP")]
    public void BuildConnectRequest_ThroughAProxyThatWithholdsCredentialHeaders_LeavesThemOut(bool udp)
    {
        var proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 3128, null) { WithholdsCredentialConnectHeaders = true };

        var request = RequestFor(proxy, udp);

        Assert.DoesNotContain("SECRET", request);
        Assert.DoesNotContain("Cookie", request, StringComparison.OrdinalIgnoreCase);
        StringAssert.Contains(request, "X-Keep: 1\r\n");
    }

    [TestMethod]
    [DataRow(false, DisplayName = "CONNECT")]
    [DataRow(true, DisplayName = "CONNECT-UDP")]
    public void BuildConnectRequest_ThroughAProxyThatWithholdsNothing_SendsCredentialHeaders(bool udp)
    {
        var proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 3128, null);

        var request = RequestFor(proxy, udp);

        StringAssert.Contains(request, "Authorization: Bearer SECRET\r\n");
        StringAssert.Contains(request, "cookie : c=1\r\n");
        StringAssert.Contains(request, "X-Keep: 1\r\n");
    }

    private static string RequestFor(ProxyEndpoint proxy, bool udp) =>
        Encoding.Latin1.GetString(udp
            ? HttpProxyTunnel.BuildConnectUdpRequest("example.com", 443, proxy, Options, null)
            : HttpProxyTunnel.BuildConnectRequest("example.com", 443, proxy, Options, null));
}
