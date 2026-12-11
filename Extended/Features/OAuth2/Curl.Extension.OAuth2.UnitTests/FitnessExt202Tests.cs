using System.Net;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Extension.OAuth2.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-202 (ADR-1614): the token and device authorization requests go through the proxy the transfer selected
/// (<c>-x</c>, the proxy variables): an <c>https</c> endpoint is tunnelled to through it, an <c>http</c> one is POSTed to
/// it in absolute form, and a host the no-proxy list exempts is asked directly.
/// </summary>
[TestClass]
public sealed class FitnessExt202Tests
{
    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 27012, null);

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
        var client = new OAuth2HttpClient(connector) { Proxy = Proxy with { Credential = new NetworkCredential("u", "p") } };

        await client.PostFormAsync(new Uri("http://tok.example:8080/token"), new OAuth2FormRequest("a=1", null), CancellationToken.None);

        Assert.AreEqual("127.0.0.1", connector.Target!.Host);
        Assert.IsTrue(connector.Target.IsForwardProxy);
        StringAssert.StartsWith(
            connection.Written,
            "POST http://tok.example:8080/token HTTP/1.1\r\nHost: tok.example:8080\r\nProxy-Authorization: Basic dTpw\r\n");
    }

    private static async Task<TransferResult> RunAsync(RecordedConnector connector, string? noProxy)
    {
        (string Name, string Value)[] options =
        [
            ("oauth2-client-credentials", "https://tok.example/token"),
            ("oauth2-client-id", "pxn"),
            ("oauth2-client-secret", "S"),
            ("oauth2-token-cache", ""),
        ];
        var hook = OAuth2Options.ActivatedBy(OAuth2OptionsTests.Given(options))!;
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("http://example.invalid/echo"),
            Output = new MemoryStream(),
            Proxy = Proxy,
            NoProxy = noProxy,
        };

        return await hook.ExecuteAsync(
            context,
            new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no"))),
            _ => ValueTask.FromResult(TransferResult.Success(0)));
    }
}
