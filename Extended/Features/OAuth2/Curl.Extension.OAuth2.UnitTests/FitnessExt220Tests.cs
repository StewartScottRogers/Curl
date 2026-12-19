using System.Diagnostics.CodeAnalysis;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-220 (ADR-1662): the token request goes through the proxy the host chooses for the token endpoint's own URL
/// (<see cref="TransferHookServices.EndpointProxySelector" />: <c>HTTPS_PROXY</c> for an <c>https</c> endpoint, whatever the
/// transfer's URL selected), and ADR-1660's refusal of a client secret over plain <c>http</c> sees that same proxy.
/// </summary>
[TestClass]
public sealed class FitnessExt220Tests
{
    private static readonly ProxyEndpoint HttpsProxy = new(ProxyKind.Http, "127.0.0.1", 27012, null);

    private static readonly ProxyEndpoint HttpProxy = new(ProxyKind.Http, "192.0.2.7", 3128, null);

    [TestMethod]
    public async Task ExecuteAsync_AnHttpsTokenEndpointWhoseSchemeSelectsAProxy_TunnelsThroughItThoughTheTransferHasNone()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));
        List<Uri> asked = [];

        var result = await RunAsync(connector, transferProxy: null, BySchemeRecording(asked), ("oauth2-client-credentials", "https://127.0.0.1:27011/token"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("127.0.0.1", connector.Target!.Host);
        Assert.AreEqual(27011, connector.Target.Port);
        Assert.AreEqual(HttpsProxy, connector.Target.Proxy);
        CollectionAssert.Contains(asked, new Uri("https://127.0.0.1:27011/token"));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnHttpsTokenEndpointWhoseSchemeSelectsNoProxy_AsksItDirectlyThoughTheTransfersProxyIsSet()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(connector, HttpProxy, EndpointProxySelection.Always(null), ("oauth2-client-credentials", "https://tok.example/token"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNull(connector.Target!.Proxy);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASecretToAPlainHttpEndpointWhoseSchemeSelectsARemoteProxy_FailsWithExit2AndAsksNothing()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(
            connector, transferProxy: null, BySchemeRecording([]), ("oauth2-client-credentials", "http://127.0.0.1:27011/token"), ("oauth2-client-secret", "S"));

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.AreEqual("--oauth2-client-credentials needs an https URL when a client secret is sent, not \"http://127.0.0.1:27011/token\".", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASecretToAPlainHttpEndpointWhoseSchemeSelectsNoProxy_AsksItDirectlyThoughTheTransfersProxyIsRemote()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(
            connector, HttpProxy, EndpointProxySelection.Always(null), ("oauth2-client-credentials", "http://127.0.0.1:27011/token"), ("oauth2-client-secret", "S"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("127.0.0.1", connector.Target!.Host);
        Assert.IsNull(connector.Target.Proxy);
        Assert.IsFalse(connector.Target.IsForwardProxy);
    }

    [TestMethod]
    public async Task ExecuteAsync_ATokenEndpointWhoseProxyTextCannotBeUsed_FailsWithTheSelectorsExitCodeAndConnectsNowhere()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(
            connector, transferProxy: null, Unusable, ("oauth2-client-credentials", "http://127.0.0.1:27011/token"), ("oauth2-client-secret", "S"));

        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual("Could not choose a proxy for 127.0.0.1: Unsupported proxy scheme for 'foo://x'", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    private static EndpointProxySelector BySchemeRecording(List<Uri> asked) =>
        (Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            asked.Add(endpoint);
            proxy = endpoint.Scheme == Uri.UriSchemeHttps ? HttpsProxy : HttpProxy;
            failure = null;
            return true;
        };

    private static bool Unusable(Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure)
    {
        proxy = null;
        failure = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "Unsupported proxy scheme for 'foo://x'");
        return false;
    }

    private static async Task<TransferResult> RunAsync(
        RecordedConnector connector, ProxyEndpoint? transferProxy, EndpointProxySelector selector, params (string Name, string Value)[] flowOptions)
    {
        (string Name, string Value)[] options = [.. flowOptions, ("oauth2-client-id", "pxn"), ("oauth2-token-cache", "")];
        var hook = OAuth2Options.ActivatedBy(OAuth2OptionsTests.Given(options))!;
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("http://127.0.0.1:27010/echo"),
            Output = new MemoryStream(),
            Proxy = transferProxy,
        };
        var services = new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no")))
        {
            EndpointProxySelector = selector,
        };

        return await hook.ExecuteAsync(context, services, _ => ValueTask.FromResult(TransferResult.Success(0)));
    }
}
