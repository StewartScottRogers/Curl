using System.Net;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Extension.OAuth2.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-202 (ADR-1621): the token and device authorization requests go through the proxy the transfer selected
/// (<c>-x</c>, the proxy variables): an <c>https</c> endpoint is tunnelled to through it, an <c>http</c> one is POSTed to
/// it in absolute form, and a host the no-proxy list exempts is asked directly.
/// </summary>
[TestClass]
public sealed class FitnessExt202Tests
{
    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 27012, null);

    private static readonly ProxyEndpoint RemoteProxy = new(ProxyKind.Http, "10.0.0.5", 3128, null);

    [TestMethod]
    public async Task ExecuteAsync_ClientCredentialsThroughAProxy_TunnelsToTheTokenEndpointThroughIt()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(connector, noProxy: null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("tok.example", connector.Target!.Host);
        Assert.AreEqual(443, connector.Target.Port);
        Assert.AreEqual(Proxy, connector.Target.Proxy);
        Assert.IsTrue(connector.Target.IgnoresInsecure);
    }

    [TestMethod]
    public async Task ExecuteAsync_ANoProxyListExemptingTheTokenEndpoint_AsksItDirectly()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(connector, noProxy: "*");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("tok.example", connector.Target!.Host);
        Assert.IsNull(connector.Target.Proxy);
    }

    [TestMethod]
    public async Task PostFormAsync_AnHttpEndpointThroughAnHttpProxyWithACredential_PostsToTheProxyInAbsoluteForm()
    {
        var connection = new RecordedConnection(FlowResponses.Token("AT"));
        var connector = new RecordedConnector(connection);
        var client = new OAuth2HttpClient(connector) { SelectProxy = EndpointProxySelection.Always(Proxy with { Credential = new NetworkCredential("u", "p") }) };

        await client.PostFormAsync(new Uri("http://tok.example:8080/token"), new OAuth2FormRequest("a=1", null), CancellationToken.None);

        Assert.AreEqual("127.0.0.1", connector.Target!.Host);
        Assert.IsTrue(connector.Target.IsForwardProxy);
        StringAssert.StartsWith(
            connection.Written,
            "POST http://tok.example:8080/token HTTP/1.1\r\nHost: tok.example:8080\r\nProxy-Authorization: Basic dTpw\r\n");
    }

    [TestMethod]
    public async Task ExecuteAsync_ASecretToAPlainHttpTokenEndpointThroughARemoteProxy_FailsWithExit2AndAsksNothing()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(connector, null, RemoteProxy, ("oauth2-client-credentials", "http://127.0.0.1:27011/token"), ("oauth2-client-secret", "S"));

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.AreEqual("--oauth2-client-credentials needs an https URL when a client secret is sent, not \"http://127.0.0.1:27011/token\".", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASecretToAPlainHttpDeviceEndpointThroughARemoteProxy_FailsNamingTheDeviceOption()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(
            connector,
            null,
            RemoteProxy,
            ("oauth2-device", "https://tok.example/token"),
            ("oauth2-device-url", "http://127.0.0.1:27011/device"),
            ("oauth2-client-secret", "S"));

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "--oauth2-device-url needs an https URL");
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:27011/token", "127.0.0.1", null, "S", DisplayName = "a loopback proxy")]
    [DataRow("http://127.0.0.1:27011/token", "[::1]", null, "S", DisplayName = "an IPv6 loopback proxy")]
    [DataRow("http://127.0.0.1:27011/token", "proxy.test", "127.0.0.1", "S", DisplayName = "an endpoint the no-proxy list exempts")]
    [DataRow("http://127.0.0.1:27011/token", "proxy.test", null, null, DisplayName = "no client secret")]
    [DataRow("https://tok.example/token", "proxy.test", null, "S", DisplayName = "an https endpoint")]
    public async Task ExecuteAsync_AFlowTheProxyCannotExposeASecretIn_AsksTheTokenEndpoint(string tokenUrl, string proxyHost, string? noProxy, string? secret)
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));
        (string, string)[] secretOption = secret is null ? [] : [("oauth2-client-secret", secret)];

        var result = await RunAsync(connector, noProxy, new ProxyEndpoint(ProxyKind.Http, proxyHost, 3128, null), [("oauth2-client-credentials", tokenUrl), .. secretOption]);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNotNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASecretToHttpsDeviceAndTokenEndpointsThroughARemoteProxy_AsksTheDeviceEndpoint()
    {
        var connector = new RecordedConnector(ConnectResult.Failed(CurlExitCode.CouldntConnect, "Connection refused"));

        var result = await RunAsync(
            connector,
            null,
            RemoteProxy,
            ("oauth2-device", "https://tok.example/token"),
            ("oauth2-device-url", "https://tok.example/device"),
            ("oauth2-client-secret", "S"));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("tok.example", connector.Target!.Host);
        Assert.AreEqual(RemoteProxy, connector.Target.Proxy);
    }

    private static Task<TransferResult> RunAsync(RecordedConnector connector, string? noProxy) =>
        RunAsync(connector, noProxy, Proxy, ("oauth2-client-credentials", "https://tok.example/token"), ("oauth2-client-secret", "S"));

    private static async Task<TransferResult> RunAsync(
        RecordedConnector connector, string? noProxy, ProxyEndpoint proxy, params (string Name, string Value)[] flowOptions)
    {
        (string Name, string Value)[] options = [.. flowOptions, ("oauth2-client-id", "pxn"), ("oauth2-token-cache", "")];
        var hook = OAuth2Options.ActivatedBy(OAuth2OptionsTests.Given(options))!;
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("http://example.invalid/echo"),
            Output = new MemoryStream(),
            Proxy = proxy,
            NoProxy = noProxy,
        };

        return await hook.ExecuteAsync(
            context,
            new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no"))),
            _ => ValueTask.FromResult(TransferResult.Success(0)));
    }
}
