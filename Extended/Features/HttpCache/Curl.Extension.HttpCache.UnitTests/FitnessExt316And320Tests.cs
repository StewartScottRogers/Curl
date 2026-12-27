using Curl.Extension.Abstractions;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness findings EXT-316 and EXT-320 (BL-7471, ADR-2002): a stored response is served only to a request that sends
/// the same request target to the same server by the same way.
/// </summary>
[TestClass]
public sealed class FitnessExt316And320Tests
{
    private const string Url = "http://127.0.0.1:27316/admin";

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("httpcache-ext316-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public async Task ExecuteAsync_ARequestTarget_IsNeitherServedAsTheUrlNorTheUrlAsIt_Ext316()
    {
        var origin = Origin();
        var other = new Curl.Protocol.Abstractions.HttpRequestOptions { RequestTarget = "/admin/secret" };
        await origin.RunAsync(Url, other);

        var plain = await origin.RunAsync(Url);
        var repeated = await origin.RunAsync(Url, other);

        Assert.AreEqual("/admin", plain.Body);
        Assert.AreEqual("/admin/secret", repeated.Body);
        Assert.HasCount(2, origin.Requests, "each repeat of the same request still hits");
    }

    [TestMethod]
    [DataRow("http://127.0.0.1:27316/pub/../admin", DisplayName = "dot segments")]
    [DataRow("http://127.0.0.1:27316/pub/%2e%2e/admin", DisplayName = "encoded dot segments")]
    public async Task ExecuteAsync_PathAsIs_IsKeyedOnThePathSent_Ext316(string asIs)
    {
        var origin = Origin();
        var first = await origin.RunAsync(asIs, pathAsIs: true);

        var plain = await origin.RunAsync(Url);
        var again = await origin.RunAsync(asIs, pathAsIs: true);

        Assert.AreEqual("/admin", plain.Body);
        Assert.AreEqual(first.Body, again.Body);
        Assert.HasCount(2, origin.Requests);
    }

    [TestMethod]
    [DataRow("npipe", @"\\.\pipe\a", @"\\.\pipe\b")]
    public async Task ExecuteAsync_ANamedPipe_KeysItsOwnEntry_Ext320(string option, string first, string second)
    {
        var origin = Origin();
        origin.Options[option] = first;
        await origin.RunAsync(Url);
        origin.Options[option] = second;
        await origin.RunAsync(Url);
        origin.Options.Remove(option);
        await origin.RunAsync(Url);
        await origin.RunAsync(Url);

        Assert.HasCount(3, origin.Requests);
    }

    [TestMethod]
    public async Task ExecuteAsync_EachWayOfReachingAServer_KeysItsOwnEntry_Adr2002()
    {
        var origin = Origin();
        ExtensionConnectionOverrides[] ways =
        [
            ExtensionConnectionOverrides.None,
            new([], []) { RoutingOptions = ["unix-socket=/run/a.sock"] },
            new([], []) { RoutingOptions = ["unix-socket=/run/b.sock"] },
            new(["127.0.0.1:27316:10.0.0.1"], []),
            new([], ["::other:80"]),
            new([], [], "pre:1080"),
        ];
        foreach (var way in ways.Concat(ways))
        {
            origin.Overrides = way;
            await origin.RunAsync(Url);
        }

        Assert.HasCount(ways.Length, origin.Requests);
    }

    [TestMethod]
    public async Task ExecuteAsync_AProxyItsUserAndItsHeaders_KeyTheirOwnEntries_Adr2002()
    {
        var origin = Origin();
        (ProxyEndpoint? Proxy, Curl.Protocol.Abstractions.HttpRequestOptions? Http)[] ways =
        [
            (null, null),
            (new(ProxyKind.Http, "proxy", 3128, null), null),
            (new(ProxyKind.Http, "proxy", 3128, new("alice", "one")), null),
            (new(ProxyKind.Http, "proxy", 3128, new("bob", "two")), null),
            (new(ProxyKind.Socks5, "proxy", 3128, null), null),
            (new(ProxyKind.Http, "proxy", 3128, null), new() { ProxyHeaders = ["Proxy-Authorization: Basic eA=="] }),
        ];
        foreach (var (proxy, http) in ways.Concat(ways))
        {
            await origin.RunAsync(Url, http, proxy);
        }

        Assert.HasCount(ways.Length, origin.Requests);
    }

    [TestMethod]
    [DataRow(HttpAuthSchemes.Negotiate)]
    [DataRow(HttpAuthSchemes.Ntlm)]
    [DataRow(HttpAuthSchemes.Any)]
    public async Task ExecuteAsync_ALoginThatMayUseTheOperatingSystemsTicket_IsNotCached_Adr2002(HttpAuthSchemes schemes)
    {
        var origin = Origin();
        var http = new Curl.Protocol.Abstractions.HttpRequestOptions { AuthSchemes = schemes };

        await origin.RunAsync(Url, http, credentials: new(string.Empty, string.Empty));
        await origin.RunAsync(Url, http, credentials: new(string.Empty, string.Empty));

        Assert.HasCount(2, origin.Requests);
    }
    [TestMethod]
    public void RoutingOptionsOf_GivesALineForEachOptionGiven()
    {
        var lines = ExtensionConnectionOverrides.RoutingOptionsOf(("doh-url", "https://doh"), ("dns-servers", null));

        CollectionAssert.AreEqual(new[] { "doh-url=https://doh" }, lines.ToArray());
    }

    private HookedCacheTransfer Origin() => new(Path.Combine(_directory, "cache"));
}
