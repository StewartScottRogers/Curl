using System.Diagnostics.CodeAnalysis;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.ObliviousHttp.Relay;

/// <summary>
/// Pins fitness finding EXT-238 (ADR-1702): the relay and the key configuration are each reached through the proxy their
/// own URL selects, not the one curl chose for the hidden target, and never directly when that proxy cannot be used.
/// </summary>
[TestClass]
public sealed class FitnessExt238Tests
{
    private const string RelayUrl = "http://relay.example:8080/ohttp";

    private static readonly ProxyEndpoint TargetProxy = new(ProxyKind.Http, "target-proxy.example", 1, null);
    private static readonly ProxyEndpoint RelayProxy = new(ProxyKind.Http, "relay-proxy.example", 2, null);
    private static readonly ProxyEndpoint KeysProxy = new(ProxyKind.Socks5, "keys-proxy.example", 3, null);

    private readonly List<Uri> asked = [];
    private readonly FakeObliviousServers servers = new();

    [TestMethod]
    public async Task ExecuteAsync_ProxiesSelectedPerUrl_SendsEachRequestThroughTheProxyOfItsOwnUrl()
    {
        TransferResult result = await ExecuteAsync("https://keys.example/k", SelectPerHost);

        Assert.IsTrue(result.IsSuccess);
        CollectionAssert.AreEqual(new[] { new Uri("https://keys.example/"), new Uri("http://relay.example:8080/") }, asked);
        AssertRoute(KeysProxy, servers.Sent[0]);
        AssertRoute(RelayProxy, servers.Sent[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_WellKnownGateway_IsAskedForByTheTargetsUrl()
    {
        await ExecuteAsync(null, SelectPerHost);

        Assert.AreEqual(new Uri("https://target.example/"), asked[0]);
        AssertRoute(TargetProxy, servers.Sent[0]);
    }

    [TestMethod]
    public async Task ExecuteAsync_RelayExemptFromTheProxy_ConnectsToItDirectlyAlthoughTheTargetHasOne()
    {
        TransferResult result = await ExecuteAsync(null, EndpointProxySelection.Always(null));

        Assert.IsTrue(result.IsSuccess);
        AssertRoute(null, servers.Sent[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_TargetHasAnAlternativeService_IsNotFollowedForTheRelay()
    {
        await ExecuteAsync(null, SelectPerHost);

        Assert.IsNull(servers.Sent[1].Http!.AltSvcRoute);
    }

    [TestMethod]
    [DataRow("keys.example", 0, DisplayName = "the key configuration's proxy")]
    [DataRow("relay.example", 1, DisplayName = "the relay's proxy")]
    public async Task ExecuteAsync_ProxyCannotBeUsed_FailsWithItsResultAndSendsNothingToThatServer(string unusableFor, int sent)
    {
        TransferResult unusable = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "Unsupported proxy syntax in 'x y'");

        TransferResult result = await ExecuteAsync(
            "https://keys.example/k",
            (Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
            {
                proxy = null;
                failure = endpoint.Host == unusableFor ? unusable : null;
                return failure is null;
            });

        Assert.AreSame(unusable, result);
        Assert.HasCount(sent, servers.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyDoesNotAnswer_FailsWithoutAnotherAttempt()
    {
        TransferResult refused = TransferResult.Failure(CurlExitCode.CouldntConnect, "Failed to connect to keys-proxy.example port 3");
        List<ITransferContext> attempts = [];

        TransferResult result = await new ObliviousHttpTransferHook(RelayUrl, "https://keys.example/k").ExecuteAsync(
            Context(),
            Services(SelectPerHost),
            context =>
            {
                attempts.Add(context);
                return ValueTask.FromResult(refused);
            });

        Assert.AreSame(refused, result);
        AssertRoute(KeysProxy, attempts.Single());
    }

    [TestMethod]
    public async Task ExecuteAsync_HostGivesNoServices_KeepsTheTransfersProxy()
    {
        await new ObliviousHttpTransferHook(RelayUrl, null).ExecuteAsync(Context(), servers.Invoke);

        AssertRoute(TargetProxy, servers.Sent[1]);
    }

    private static void AssertRoute(ProxyEndpoint? expected, ITransferContext sent)
    {
        Assert.AreEqual(expected, sent.Proxy);
        Assert.AreEqual(expected, sent.Http!.ForwardProxy);
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("https://target.example/hidden"),
        Output = new MemoryStream(),
        Proxy = TargetProxy,
        Http = new HttpRequestOptions
        {
            ForwardProxy = TargetProxy,
            AltSvcRoute = new AltSvcRoute("h1", new AltSvcAlternative("h1", "alternative.example", 444)),
        },
    };

    private static TransferHookServices Services(EndpointProxySelector selectProxy) =>
        new(new UnusedNetwork(), new UnusedNetwork()) { EndpointProxySelector = selectProxy };

    private async Task<TransferResult> ExecuteAsync(string? keys, EndpointProxySelector selectProxy) =>
        await new ObliviousHttpTransferHook(RelayUrl, keys).ExecuteAsync(Context(), Services(selectProxy), servers.Invoke);

    private bool SelectPerHost(Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure)
    {
        asked.Add(endpoint);
        proxy = endpoint.Host switch { "relay.example" => RelayProxy, "keys.example" => KeysProxy, _ => TargetProxy };
        failure = null;
        return true;
    }

    /// <summary>Fails the test if the hook opens a connection itself instead of asking curl's handler.</summary>
    private sealed class UnusedNetwork : IConnector, IConnectionListener
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The connector was used.");

        public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The listener was used.");
    }
}
