using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Security.Cryptography;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.PrivacyPass.Http;
using Curl.Extension.PrivacyPass.Options;
using Curl.Extension.PrivacyPass.Tokens;
using Curl.Extension.PrivacyPass.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.PrivacyPass;

/// <summary>
/// EXT-234 (ADR-1691): <c>--privacy-pass</c>'s requests to the issuer go through the proxy chosen for each request's own
/// URL (ADR-1662), and nothing is connected directly when that proxy cannot be used or does not answer.
/// </summary>
[TestClass]
public sealed class FitnessExt234Tests
{
    private static readonly ProxyEndpoint HttpProxy = new(ProxyKind.Http, "proxy.test", 3128, new NetworkCredential("u", "p"));

    private static readonly string Directory =
        $$"""{"issuer-request-uri": "/issue", "token-keys": [{"token-type": 2, "token-key": "{{Base64Url.Encode(TestIssuer.Spki)}}"}]}""";

    private readonly List<ConnectTarget> targets = [];
    private readonly List<Uri> asked = [];

    [TestMethod]
    public async Task ExecuteAsync_HttpIssuerThroughAnHttpProxy_SendsTheDirectoryAndTokenRequestsToTheProxy()
    {
        var directory = new Http.RecordedConnection(PrivacyPassIssuerDirectoryTests.Answer(200, Directory));
        var token = new Http.RecordedConnection(TestIssuer.Response(403, []));

        await RunAsync("http://issuer.example:8080", Selecting(HttpProxy), null, directory, token);

        Assert.HasCount(2, targets);
        foreach (var target in targets)
        {
            Assert.AreEqual(("proxy.test", 3128, true), (target.Host, target.Port, target.IsForwardProxy));
            Assert.AreSame(HttpProxy, target.ForwardProxy);
        }

        StringAssert.StartsWith(
            directory.Written,
            "GET http://issuer.example:8080/.well-known/private-token-issuer-directory HTTP/1.1\r\nHost: issuer.example:8080\r\nProxy-Authorization: Basic dTpw\r\n");
        StringAssert.StartsWith(
            token.Written,
            "POST http://issuer.example:8080/issue HTTP/1.1\r\nHost: issuer.example:8080\r\nProxy-Authorization: Basic dTpw\r\n");
        CollectionAssert.AreEqual(
            new[] { "http://issuer.example:8080/.well-known/private-token-issuer-directory", "http://issuer.example:8080/issue" },
            asked.Select(url => url.AbsoluteUri).ToArray());
    }

    [TestMethod]
    [DataRow("https://issuer.example/token-request", ProxyKind.Http, DisplayName = "https issuer through an HTTP proxy")]
    [DataRow("http://issuer.example/token-request", ProxyKind.Socks5Hostname, DisplayName = "http issuer through a SOCKS proxy")]
    public async Task ExecuteAsync_TunnelledIssuer_ConnectsThroughTheProxyWithItsCredential(string issuer, ProxyKind kind)
    {
        var proxy = HttpProxy with { Kind = kind };
        var token = new Http.RecordedConnection(TestIssuer.Response(403, []));

        await RunAsync(issuer, Selecting(proxy), null, token);

        Assert.AreSame(proxy, targets.Single().Proxy);
        Assert.AreEqual("issuer.example", targets[0].Host);
        StringAssert.StartsWith(token.Written, "POST /token-request HTTP/1.1\r\n");
        Assert.DoesNotContain("Proxy-Authorization", token.Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_IssuerHostInTheNoProxyList_ConnectsDirectly()
    {
        await RunAsync("http://issuer.example/token-request", Selecting(HttpProxy), "issuer.example", new Http.RecordedConnection(TestIssuer.Response(403, [])));

        Assert.AreEqual(new ConnectTarget("issuer.example", 80, false) { IgnoresInsecure = true }, targets.Single());
    }

    [TestMethod]
    public async Task ExecuteAsync_HostWithNoSelector_UsesTheTransfersProxy()
    {
        await RunAsync("https://issuer.example/token-request", null, null, new Http.RecordedConnection(TestIssuer.Response(403, [])));

        Assert.AreSame(HttpProxy, targets.Single().Proxy);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyTheSelectorCannotUse_FailsWithItsExitCodeAndConnectsNothing()
    {
        EndpointProxySelector unusable = (Uri _, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            proxy = null;
            failure = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "Unsupported proxy");
            return false;
        };

        var result = await RunAsync("http://issuer.example", unusable, null);

        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "Unsupported proxy");
        Assert.IsEmpty(targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_DeadProxy_FailsAfterTheOneConnectToTheProxy()
    {
        var result = await RunAsync("http://issuer.example", Selecting(HttpProxy), null);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("proxy.test", targets.Single().Host);
    }

    private static EndpointProxySelector Selecting(ProxyEndpoint selected) => EndpointProxySelection.Always(selected);

    // Runs the hook over a transfer answered 401; a connect past the given connections fails.
    private async Task<TransferResult> RunAsync(string issuer, EndpointProxySelector? selector, string? noProxy, params IConnection[] connections)
    {
        EndpointProxySelector? recording = selector is null
            ? null
            : (Uri url, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
            {
                asked.Add(url);
                return selector(url, out proxy, out failure);
            };
        var services = new TransferHookServices(new RecordingConnector(connections, targets), new NoListener()) { EndpointProxySelector = recording };
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("http://origin.example/login"),
            Output = new MemoryStream(),
            Proxy = HttpProxy,
            NoProxy = noProxy,
        };
        var challenged = TransferResult.Success(0) with
        {
            Report = new TransferReport { ResponseCode = 401, ResponseHeaders = [new("WWW-Authenticate", TestIssuer.WwwAuthenticate)] },
        };

        return await new PrivacyPassTransferHook(new Uri(issuer), RandomNumberGenerator.GetBytes)
            .ExecuteAsync(context, services, _ => ValueTask.FromResult(challenged));
    }

    private sealed class RecordingConnector(IConnection[] connections, List<ConnectTarget> targets) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            targets.Add(target);
            return ValueTask.FromResult(targets.Count <= connections.Length
                ? ConnectResult.Connected(connections[targets.Count - 1])
                : ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));
        }
    }

    private sealed class NoListener : IConnectionListener
    {
        public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ListenResult.Failed(CurlExitCode.CouldntConnect, "no"));
    }
}
