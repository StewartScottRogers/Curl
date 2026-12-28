using System.Net;
using System.Text;

using Curl.Authentication;
using Curl.Http2;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins BL-7531 as curl 8.24.0 does it through an HTTP/2 proxy (measured): every CONNECT, an FTP data connection's too,
/// carries the Basic credential at once. A 407 is not retried there (exit 7), so no Digest value is ever kept.
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    [DataRow(null, "proxy-authorization: Basic dTpw", DisplayName = "the control connection")]
    [DataRow("Basic dTpw", "proxy-authorization: Basic dTpw", DisplayName = "a data connection given a kept value")]
    public async Task ConnectAsync_ThroughAnH2ProxyWithACredential_SendsBasicWithTheFirstConnect(string? kept, string expected)
    {
        var proxyTls = new ScriptedConnection(ProxyFrames(StatusHeaders(1, "200")));
        var options = HttpProxyTunnelOptions.Default with { ProxyHttp2 = true, ProxyAuthenticator = new BasicAndBearerAuthenticator(Encoding.UTF8) };
        var connector = new TcpConnector(
            new FakeDnsResolver(ProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection([]) },
            new AlpnRecordingTlsProvider(proxyTls, "h2"),
            new ManualTimeProvider(),
            options);
        var proxy = HttpsProxy with { Credential = new NetworkCredential("u", "p") };

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Proxy = proxy, ProxyAuthorizationKept = kept });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        var headers = (await ReadClientFramesAsync(proxyTls.Written)).Single(frame => frame.Type == Http2FrameType.Headers);
        var fields = new HpackDecoder().Decode(Http2FramePayloadParser.ParseHeaders(headers).Fragment.Span).Select(field => $"{field.Name}: {field.Value}").ToArray();
        CollectionAssert.Contains(fields, expected);
    }
}
