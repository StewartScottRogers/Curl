using System.Diagnostics.CodeAnalysis;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OpenTelemetry.Otlp;

namespace Curl.Extension.OpenTelemetry.UnitTests;

/// <summary>
/// EXT-220 (ADR-1662): the <c>--otel-endpoint</c> export goes through the proxy the host chooses for the collector's own
/// URL (<see cref="TransferHookServices.EndpointProxySelector" />: <c>http_proxy</c> for an <c>http</c> collector), not the
/// one the transfer's URL selected, and a proxy text that cannot be used fails the export before any connection.
/// </summary>
[TestClass]
public sealed class FitnessExt220Tests
{
    private const string Endpoint = "http://otel.example:27096/v1/traces";

    private static readonly ProxyEndpoint HttpProxy = new(ProxyKind.Http, "127.0.0.1", 27012, null);

    [TestMethod]
    public async Task ExecuteAsync_AnHttpCollectorWhoseSchemeSelectsAProxy_PostsTheSpanToItThoughTheHttpsTransferHasNone()
    {
        var connection = new RecordedConnection("HTTP/1.1 200 OK\r\n\r\n");
        var connector = new RecordedConnector(connection);
        var hook = new OpenTelemetryTransferHook(Endpoint, bytes => bytes.Fill(7));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("https://127.0.0.1:27011/k7"),
            Output = Stream.Null,
            Http = new HttpRequestOptions(),
        };
        var services = new TransferHookServices(connector, connector) { EndpointProxySelector = HttpProxyForHttpOnly };

        await hook.ExecuteAsync(context, services, _ => ValueTask.FromResult(TransferResult.Success(0)));

        Assert.AreEqual("127.0.0.1", connector.Target!.Host);
        Assert.AreEqual(27012, connector.Target.Port);
        Assert.IsTrue(connector.Target.IsForwardProxy);
        StringAssert.StartsWith(connection.Written, "POST http://otel.example:27096/v1/traces HTTP/1.1\r\n");
    }

    [TestMethod]
    public async Task ExportAsync_ACollectorWhoseProxyTextCannotBeUsed_FailsNamingWhyAndConnectsNowhere()
    {
        var connector = new RecordedConnector(new RecordedConnection("HTTP/1.1 200 OK\r\n\r\n"));

        var failure = await new OtlpHttpExporter(connector) { SelectProxy = Unusable }.ExportAsync(Endpoint, [], CancellationToken.None);

        Assert.AreEqual("could not choose a proxy for otel.example: Unsupported proxy scheme for 'foo://x'", failure);
        Assert.IsNull(connector.Target);
    }

    private static bool HttpProxyForHttpOnly(Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure)
    {
        proxy = endpoint.Scheme == Uri.UriSchemeHttp ? HttpProxy : null;
        failure = null;
        return true;
    }

    private static bool Unusable(Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure)
    {
        proxy = null;
        failure = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "Unsupported proxy scheme for 'foo://x'");
        return false;
    }
}
