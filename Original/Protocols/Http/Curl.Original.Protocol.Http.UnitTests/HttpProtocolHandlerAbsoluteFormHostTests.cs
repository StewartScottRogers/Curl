using System.Text;
using Curl.Authentication;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// A transfer through an HTTP proxy sends the absolute-form target. A host whose UTS 46 mapping holds a
/// slash (<c>a℀b.test</c>) never reaches it: curl 8.24.0 refuses the converted host with exit 3 (GF-0156),
/// which the URL parser pins.
/// </summary>
[TestClass]
public sealed class HttpProtocolHandlerAbsoluteFormHostTests
{
    private const string OkResponse = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ExecuteAsync_ProxiedIpv6Literal_SendsTheAbsoluteFormRequest()
    {
        (TransferResult result, string written) = await RunThroughProxyAsync("http://[::1]:8080/");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.StartsWith("GET http://[::1]:8080/ HTTP/1.1\r\n", written);
    }

    /// <summary>
    /// Runs one transfer of <paramref name="url" /> through an HTTP proxy that would answer a 200,
    /// and gives the result and the bytes sent to the proxy.
    /// </summary>
    private async Task<(TransferResult Result, string Written)> RunThroughProxyAsync(string url)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        TurnTakingConnection connection = new(65536, OkResponse);
        HttpRequestOptions options = new() { ForwardProxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 18183, null) };
        TransferContext context = new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Http = options, Events = new RecordingTransferEvents() };
        diagnostics.Arrange("url, wire host", $"{url}, {context.Url.IdnHost}");
        HttpProtocolHandler handler = new(QueueConnector.For(connection), new BasicAndBearerAuthenticator(Encoding.UTF8));

        TransferResult result = await handler.ExecuteAsync(context);

        diagnostics.Act("exit, request", $"{result.ExitCode}, {connection.Written}");
        return (result, connection.Written);
    }
}
