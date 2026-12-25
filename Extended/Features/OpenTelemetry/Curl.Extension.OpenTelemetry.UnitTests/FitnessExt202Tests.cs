using System.Net;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OpenTelemetry.Otlp;

namespace Curl.Extension.OpenTelemetry.UnitTests;

/// <summary>
/// EXT-202: the <c>--otel-endpoint</c> export goes through the proxy the transfer selected (<c>-x</c>, the proxy
/// variables), as ADR-1134 says it does: an <c>http</c> collector is POSTed to an HTTP proxy in absolute form, an
/// <c>https</c> one is tunnelled, and <c>--noproxy</c> restores the direct connection (ADR-1621).
/// </summary>
[TestClass]
public sealed class FitnessExt202Tests
{
    private const string Endpoint = "http://otel.example:27096/v1/traces";

    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 27012, null);

    [TestMethod]
    public async Task ExecuteAsync_ATransferThroughAnHttpProxy_PostsTheSpanToTheProxyInAbsoluteForm()
    {
        var (connector, connection) = await ExportThroughHookAsync(noProxy: null);

        Assert.AreEqual("127.0.0.1", connector.Target!.Host);
        Assert.AreEqual(27012, connector.Target.Port);
        Assert.IsTrue(connector.Target.IsForwardProxy);
        Assert.AreEqual(Proxy, connector.Target.ForwardProxy);
        StringAssert.StartsWith(connection.Written, "POST http://otel.example:27096/v1/traces HTTP/1.1\r\nHost: otel.example:27096\r\n");
    }

    [TestMethod]
    public async Task ExecuteAsync_ANoProxyListExemptingEveryHost_ConnectsToTheCollectorDirectly()
    {
        var (connector, connection) = await ExportThroughHookAsync(noProxy: "*");

        Assert.AreEqual("otel.example", connector.Target!.Host);
        Assert.IsNull(connector.Target.Proxy);
        Assert.IsFalse(connector.Target.IsForwardProxy);
        StringAssert.StartsWith(connection.Written, "POST /v1/traces HTTP/1.1\r\n");
    }

    [TestMethod]
    public async Task ExportAsync_AnHttpsCollectorThroughAProxy_TunnelsToTheCollectorThroughIt()
    {
        var connection = new RecordedConnection("HTTP/1.1 200 OK\r\n\r\n");
        var connector = new RecordedConnector(connection);

        var failure = await new OtlpHttpExporter(connector) { SelectProxy = EndpointProxySelection.Always(Proxy) }.ExportAsync("https://otel.example/v1/traces", [], CancellationToken.None);

        Assert.IsNull(failure);
        Assert.AreEqual("otel.example", connector.Target!.Host);
        Assert.AreEqual(443, connector.Target.Port);
        Assert.AreEqual(Proxy, connector.Target.Proxy);
        Assert.IsTrue(connector.Target.IgnoresInsecure);
        StringAssert.StartsWith(connection.Written, "POST /v1/traces HTTP/1.1\r\n");
    }

    [TestMethod]
    public async Task ExportAsync_AForwardingProxyWithACredential_SendsItBasicProxyAuthorization()
    {
        var connection = new RecordedConnection("HTTP/1.1 200 OK\r\n\r\n");
        var proxy = Proxy with { Credential = new NetworkCredential("u", "p") };

        _ = await new OtlpHttpExporter(new RecordedConnector(connection)) { SelectProxy = EndpointProxySelection.Always(proxy) }.ExportAsync(Endpoint, [], CancellationToken.None);

        StringAssert.Contains(connection.Written, "\r\nProxy-Authorization: Basic dTpw\r\n");
    }

    private static async Task<(RecordedConnector Connector, RecordedConnection Connection)> ExportThroughHookAsync(string? noProxy)
    {
        var connection = new RecordedConnection("HTTP/1.1 200 OK\r\n\r\n");
        var connector = new RecordedConnector(connection);
        var hook = new OpenTelemetryTransferHook(Endpoint, bytes => bytes.Fill(7));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("http://example.invalid/k4"),
            Output = Stream.Null,
            Http = new HttpRequestOptions(),
            Proxy = Proxy,
            NoProxy = noProxy,
        };

        await hook.ExecuteAsync(context, new TransferHookServices(connector, connector), _ => ValueTask.FromResult(TransferResult.Success(0)));
        return (connector, connection);
    }
}
