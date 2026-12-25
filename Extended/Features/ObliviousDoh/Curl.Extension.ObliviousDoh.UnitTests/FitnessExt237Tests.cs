using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Resolution;
using Curl.Extension.ObliviousDoh.Http;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.ObliviousDoh;

/// <summary>
/// EXT-237 (ADR-1701): the requests to the ODoH target and proxy go through the proxy chosen for each request's own URL,
/// and nothing connects to either directly when that proxy cannot be used or does not answer.
/// </summary>
[TestClass]
public sealed class FitnessExt237Tests
{
    private static readonly ProxyEndpoint HttpProxy = new(ProxyKind.Http, "proxy.test", 3128, new NetworkCredential("u", "p"));
    private static readonly ProxyEndpoint SocksProxy = new(ProxyKind.Socks5, "proxy.test", 1080, null);

    [TestMethod]
    public async Task ResolveAsync_SocksProxy_TunnelsTheConfigsAndEveryQueryThroughIt()
    {
        using var target = new TestTarget();
        FakeConnector connector = Answering(target);

        IReadOnlyList<IPAddress> addresses = await ResolverOf(connector, "http", EndpointProxySelection.Always(SocksProxy)).ResolveAsync("www.example.test", CancellationToken.None);

        Assert.HasCount(2, addresses);
        CollectionAssert.AreEqual(new[] { "target.example", "relay.example", "relay.example" }, connector.Targets.Select(connect => connect.Host).ToArray());
        Assert.IsTrue(connector.Targets.All(connect => ReferenceEquals(connect.Proxy, SocksProxy)));
        StringAssert.StartsWith(Written(connector, 0), "GET /.well-known/odohconfigs HTTP/1.1\r\n");
    }

    [TestMethod]
    public async Task ResolveAsync_HttpProxyAndHttpUrls_ForwardsEveryRequestToItWithItsCredential()
    {
        using var target = new TestTarget();
        FakeConnector connector = Answering(target);

        IReadOnlyList<IPAddress> addresses = await ResolverOf(connector, "http", EndpointProxySelection.Always(HttpProxy)).ResolveAsync("www.example.test", CancellationToken.None);

        Assert.HasCount(2, addresses);
        Assert.HasCount(3, connector.Targets);
        Assert.IsTrue(connector.Targets.All(connect => connect is { Host: "proxy.test", Port: 3128, IsForwardProxy: true }));
        StringAssert.StartsWith(
            Written(connector, 0),
            "GET http://target.example/.well-known/odohconfigs HTTP/1.1\r\nHost: target.example\r\nProxy-Authorization: Basic dTpw\r\n");
        StringAssert.StartsWith(
            Written(connector, 1),
            "POST http://relay.example/proxy?targethost=target.example&targetpath=/dns-query HTTP/1.1\r\nHost: relay.example\r\nProxy-Authorization: Basic dTpw\r\n");
    }

    [TestMethod]
    public async Task ResolveAsync_HttpProxyAndHttpsUrls_TunnelsWithoutSendingItsCredentialToTheTarget()
    {
        using var target = new TestTarget();
        FakeConnector connector = Answering(target);

        _ = await ResolverOf(connector, "https", EndpointProxySelection.Always(HttpProxy)).ResolveAsync("www.example.test", CancellationToken.None);

        Assert.HasCount(3, connector.Targets);
        Assert.IsTrue(connector.Targets.All(connect => connect.UseTls && ReferenceEquals(connect.Proxy, HttpProxy)));
        Assert.IsTrue(connector.Targets.All(connect => !connect.IgnoresInsecure), "-k still holds for the ODoH connections (BL-6389)");
        Assert.DoesNotContain("Proxy-Authorization", Written(connector, 0));
    }

    [TestMethod]
    public async Task ResolveAsync_ProxyChosenByUrl_AsksForEachRequestsOwnUrl()
    {
        using var target = new TestTarget();
        FakeConnector connector = Answering(target);
        EndpointProxySelector onlyTheTarget = (Uri url, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            proxy = url.Host == "target.example" ? SocksProxy : null;
            failure = null;
            return true;
        };

        _ = await ResolverOf(connector, "http", onlyTheTarget).ResolveAsync("www.example.test", CancellationToken.None);

        Assert.AreSame(SocksProxy, connector.Targets[0].Proxy);
        Assert.AreEqual(new ConnectTarget("relay.example", 80, false), connector.Targets[1]);
    }

    [TestMethod]
    public async Task ResolveWithFailureReasonAsync_ProxyThatCannotBeUsed_ResolvesNothingAndConnectsNothing()
    {
        FakeConnector connector = new(_ => throw new AssertFailedException("nothing may be sent"));
        EndpointProxySelector unusable = (Uri _, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            proxy = null;
            failure = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "Unsupported proxy");
            return false;
        };

        DnsResolution resolution = await ResolverOf(connector, "http", unusable).ResolveWithFailureReasonAsync("www.example.test", CancellationToken.None);

        Assert.IsEmpty(resolution.Addresses);
        Assert.AreEqual(DnsLookupFailure.ObliviousDohTargetUnreachable, resolution.Failure);
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Socks5)]
    public async Task ResolverOver_ProxyThatDoesNotAnswer_DialsOnlyTheProxyAndResolvesNothing(ProxyKind kind)
    {
        RefusingTcpDialer dialer = new();

        IReadOnlyList<IPAddress> addresses = await HookResolver(dialer, new ProxyEndpoint(kind, "127.0.0.1", 1080, null)).ResolveAsync("www.example.test", CancellationToken.None);

        Assert.IsEmpty(addresses);
        CollectionAssert.AreEqual(new[] { new IPEndPoint(IPAddress.Loopback, 1080) }, dialer.Dialled, "the target may not be dialled directly");
    }

    [TestMethod]
    public async Task ResolverOver_NoProxy_DialsTheTarget()
    {
        RefusingTcpDialer dialer = new();

        _ = await HookResolver(dialer, proxy: null).ResolveAsync("www.example.test", CancellationToken.None);

        CollectionAssert.AreEqual(new[] { new IPEndPoint(IPAddress.Loopback, 8053) }, dialer.Dialled);
    }
    [TestMethod]
    [DataRow(null, null, null)]
    [DataRow("", null, null)]
    [DataRow("nosuch://127.0.0.1:1", null, null)]
    [DataRow("127.0.0.1:1090", ProxyKind.Socks4, 1090)]
    [DataRow("socks5h://127.0.0.1:1091", ProxyKind.Socks5Hostname, 1091)]
    public void PreProxyOf_PreProxyText_ReadsItAsCurlDoes(string? text, ProxyKind? kind, int? port)
    {
        ProxyEndpoint? preProxy = ObliviousDohResolverHook.PreProxyOf(text);

        Assert.AreEqual(kind, preProxy?.Kind);
        Assert.AreEqual(port, preProxy?.Port);
    }

    private static IDnsResolver HookResolver(RefusingTcpDialer dialer, ProxyEndpoint? proxy)
    {
        ObliviousDohEndpoints endpoints = ObliviousDohEndpoints.Parse("http://127.0.0.1:8053/proxy", "http://127.0.0.1:8053/dns-query");
        return new ObliviousDohResolverHook(endpoints, new TlsClientOptions(), ExtensionConnectionOverrides.None) { Dialer = dialer }
            .ResolverOver(new SystemDnsResolver(), new ResolverHookServices(CertificateCheckHooks.None, EndpointProxySelection.Always(proxy)));
    }
    private static ObliviousDohResolver ResolverOf(FakeConnector connector, string scheme, EndpointProxySelector selectProxy) =>
        new(new ObliviousDohHttpClient(connector) { SelectProxy = selectProxy }, ObliviousDohEndpoints.Parse($"{scheme}://relay.example/proxy", $"{scheme}://target.example/dns-query"));

    private static FakeConnector Answering(TestTarget target) =>
        new(request => request[0] == (byte)'G'
            ? FakeConnector.Ok(target.ConfigsBytes())
            : FakeConnector.Ok(target.Respond(FakeConnector.BodyOf(request), TestTarget.AnswerTo)));

    private static string Written(FakeConnector connector, int index) => Encoding.Latin1.GetString([.. connector.Connections[index].Written]);

    /// <summary>Records each address dialled and refuses it.</summary>
    private sealed class RefusingTcpDialer : ITcpDialer
    {
        public List<IPEndPoint> Dialled { get; } = [];

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            Dialled.Add(endPoint);
            throw new SocketException((int)SocketError.ConnectionRefused);
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new AssertFailedException("No Unix socket is dialled.");
    }
}
