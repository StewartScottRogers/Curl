using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-216 (ADR-1660): a client secret goes to a plain-<c>http</c> endpoint through a proxy only when every hop of the
/// proxy route stays on this machine, so a <c>--preproxy</c> that is not at a loopback address, or a <c>--resolve</c> entry
/// that pins the proxy or the pre-proxy to an address that is not loopback, is refused before any request, as a remote
/// <c>-x</c> is (ADR-1621).
/// </summary>
[TestClass]
public sealed class FitnessExt216Tests
{
    private const string TokenUrl = "http://127.0.0.1:27011/token";

    private static readonly ProxyEndpoint LoopbackProxy = new(ProxyKind.Http, "127.0.0.1", 3128, null);

    [TestMethod]
    [DataRow("socks5://192.0.2.7:1080", DisplayName = "a remote SOCKS5 pre-proxy")]
    [DataRow("socks5h://[2001:db8::1]:1080", DisplayName = "a remote IPv6 pre-proxy")]
    [DataRow("prefix.test", DisplayName = "a pre-proxy named by host name")]
    [DataRow("unknown://127.0.0.1:1080", DisplayName = "a pre-proxy that does not parse")]
    public async Task ExecuteAsync_ASecretToAPlainHttpTokenEndpointBehindAPreProxyOffLoopback_FailsWithExit2AndAsksNothing(string preProxy)
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(connector, LoopbackProxy, new([], [], preProxy), ("oauth2-client-credentials", TokenUrl));

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.AreEqual($"--oauth2-client-credentials needs an https URL when a client secret is sent, not \"{TokenUrl}\".", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASecretToAPlainHttpDeviceEndpointBehindARemotePreProxy_FailsNamingTheDeviceOption()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(
            connector,
            LoopbackProxy,
            new([], [], "socks5://192.0.2.7:1080"),
            ("oauth2-device", "https://tok.example/token"),
            ("oauth2-device-url", "http://127.0.0.1:27011/device"));

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "--oauth2-device-url needs an https URL");
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    [DataRow("127.0.0.1:3128:192.0.2.7", null, DisplayName = "the proxy pinned off loopback")]
    [DataRow("*:3128:192.0.2.7", null, DisplayName = "every host on the proxy's port pinned off loopback")]
    [DataRow("127.0.0.1:1080:127.0.0.1,192.0.2.7", "socks5://127.0.0.1:1080", DisplayName = "the pre-proxy pinned partly off loopback")]
    public async Task ExecuteAsync_ASecretThroughALoopbackProxyRouteThatResolvePinsOffLoopback_FailsWithExit2(string resolve, string? preProxy)
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(connector, LoopbackProxy, new([resolve], [], preProxy), ("oauth2-client-credentials", TokenUrl));

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    [DataRow("127.0.0.1", null, null, DisplayName = "a loopback proxy and no pre-proxy")]
    [DataRow("127.0.0.1", "socks5://127.0.0.1:1080", null, DisplayName = "a loopback SOCKS5 pre-proxy")]
    [DataRow("127.0.0.1", "[::1]:1080", null, DisplayName = "an IPv6 loopback pre-proxy with no scheme")]
    [DataRow("127.0.0.1", "", null, DisplayName = "an empty pre-proxy")]
    [DataRow("proxy.test", "socks5://127.0.0.1:1080", "proxy.test:3128:127.0.0.1", DisplayName = "a named proxy resolve pins to loopback")]
    public async Task ExecuteAsync_ASecretThroughAProxyRouteThatStaysOnLoopback_AsksTheTokenEndpoint(string proxyHost, string? preProxy, string? resolve)
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));
        string[] resolveEntries = resolve is null ? [] : [resolve];

        var result = await RunAsync(
            connector,
            new ProxyEndpoint(ProxyKind.Http, proxyHost, 3128, null),
            new(resolveEntries, [], preProxy),
            ("oauth2-client-credentials", TokenUrl));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNotNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASecretToAnHttpsTokenEndpointBehindARemotePreProxy_AsksTheTokenEndpoint()
    {
        var connector = new RecordedConnector(new RecordedConnection(FlowResponses.Token("AT")));

        var result = await RunAsync(connector, LoopbackProxy, new([], [], "socks5://192.0.2.7:1080"), ("oauth2-client-credentials", "https://tok.example/token"));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("tok.example", connector.Target!.Host);
    }

    private static async Task<TransferResult> RunAsync(
        RecordedConnector connector, ProxyEndpoint proxy, ExtensionConnectionOverrides overrides, params (string Name, string Value)[] flowOptions)
    {
        (string Name, string Value)[] options = [.. flowOptions, ("oauth2-client-id", "offhost"), ("oauth2-client-secret", "PREPROXYSECRET"), ("oauth2-token-cache", "")];
        var values = new ExtensionOptionValues(options.ToDictionary(option => option.Name, option => option.Value), connectionOverrides: overrides);
        var hook = OAuth2Options.ActivatedBy(values)!;
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("http://127.0.0.1:27011/echo"),
            Output = new MemoryStream(),
            Proxy = proxy,
        };

        return await hook.ExecuteAsync(
            context,
            new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no"))),
            _ => ValueTask.FromResult(TransferResult.Success(0)));
    }
}
