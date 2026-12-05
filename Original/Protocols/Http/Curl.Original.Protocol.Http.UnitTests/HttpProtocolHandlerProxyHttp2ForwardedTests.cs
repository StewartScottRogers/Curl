using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-257 (BL-6217): under <c>--proxy-http2</c> the handshake with an HTTPS forward proxy offers
/// <c>h2</c> then <c>http/1.1</c>, as curl 8.23.0 does; every other forward proxy leaves the offer to the connector.
/// </summary>
[TestClass]
public sealed class HttpProtocolHandlerProxyHttp2ForwardedTests
{
    private const string OkResponse = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nhi";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(ProxyKind.Https, true, "h2,http/1.1")]
    [DataRow(ProxyKind.Https, false, "")]
    [DataRow(ProxyKind.Http, true, "")]
    public async Task ExecuteAsync_ForwardingProxy_OffersH2OnlyToAnHttpsProxyUnderProxyHttp2(ProxyKind kind, bool proxyHttp2, string expected)
    {
        QueueConnector connector = QueueConnector.For(new TurnTakingConnection(int.MaxValue, OkResponse));
        HttpRequestOptions options = new() { ForwardProxy = new ProxyEndpoint(kind, "127.0.0.1", 18652, null), ProxyHttp2 = proxyHttp2 };
        Diagnostics.Arrange("proxy kind, --proxy-http2", $"{kind}, {proxyHttp2}");

        await new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("http://a/"), Output = new MemoryStream(), Events = new RecordingTransferEvents(), Http = options });

        string offered = string.Join(",", connector.Targets.Single().ApplicationProtocols ?? []);
        Diagnostics.Assert("offered", expected, offered);
        Assert.AreEqual(expected, offered);
    }

    [TestMethod]
    [DataRow("GET http://r3-httpbin:8080/get HTTP/1.1\r\nHost: r3-httpbin:8080\r\nAccept: */*\r\n\r\n", "/get")]
    [DataRow("GET https://h/a/b?q=1 HTTP/1.1\r\nHost: h\r\n\r\n", "/a/b?q=1")]
    [DataRow("GET http://h HTTP/1.1\r\nHost: h\r\n\r\n", "/")]
    [DataRow("GET http://h?q=1 HTTP/1.1\r\nHost: h\r\n\r\n", "/?q=1")]
    [DataRow("GET /x?u=http://y/z HTTP/1.1\r\nHost: h\r\n\r\n", "/x?u=http://y/z")]
    public void Of_ARequestTargetInAbsoluteForm_SendsOnlyItsPathAndQueryAsPath(string head, string expectedPath)
    {
        string path = Http2RequestHeaders.Of(System.Text.Encoding.Latin1.GetBytes(head), "http").Single(field => field.Name == ":path").Value;

        Diagnostics.Assert("path", expectedPath, path);
        Assert.AreEqual(expectedPath, path);
    }
}
