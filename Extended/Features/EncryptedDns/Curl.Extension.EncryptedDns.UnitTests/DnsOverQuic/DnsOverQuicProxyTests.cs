using System.Diagnostics.CodeAnalysis;
using System.Net;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Resolution;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns.DnsOverQuic;

/// <summary>
/// A <c>--dns-over-quic</c> lookup's datagrams go through the proxy the transfer's options select for the server, and never
/// directly when that proxy cannot be used, does not answer or cannot carry UDP (BL-7094, ADR-1716).
/// </summary>
[TestClass]
public sealed class DnsOverQuicProxyTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Http10)]
    [DataRow(ProxyKind.Https)]
    [DataRow(ProxyKind.Socks5)]
    [DataRow(ProxyKind.Socks5Hostname)]
    public async Task OpenAsync_ProxyThatCarriesUdp_OpensTheChannelThroughItOnly(ProxyKind kind)
    {
        ProxyEndpoint proxy = ProxyOf(kind);
        FakeDatagramConnector direct = new(null);
        UdpTunnelRecordingConnector tunnels = new();

        _ = await new ProxySelectingDatagramConnector(direct, tunnels, EndpointProxySelection.Always(proxy)).OpenAsync("2001:db8::53", 853, TestContext.CancellationToken);

        ConnectTarget target = tunnels.Targets.Single();
        Assert.AreEqual(("2001:db8::53", 853), (target.Host, target.Port));
        Assert.AreSame(proxy, target.Proxy);
        Assert.IsEmpty(direct.Opens);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks4, DisplayName = "SOCKS4 has no UDP")]
    [DataRow(ProxyKind.Socks4a, DisplayName = "SOCKS4a has no UDP")]
    public async Task OpenAsync_ProxyThatCannotCarryUdp_FailsAndOpensNothing(ProxyKind kind)
    {
        FakeDatagramConnector direct = new(null);
        UdpTunnelRecordingConnector tunnels = new();

        DatagramOpenResult result = await new ProxySelectingDatagramConnector(direct, tunnels, EndpointProxySelection.Always(ProxyOf(kind))).OpenAsync("doq.example", 853, TestContext.CancellationToken);

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual("DNS over QUIC cannot go through the proxy 127.0.0.1:1080", result.ErrorMessage);
        Assert.IsEmpty(tunnels.Targets);
        Assert.IsEmpty(direct.Opens);
    }

    [TestMethod]
    public async Task OpenAsync_ProxyThatCannotBeUsed_FailsAndOpensNothing()
    {
        FakeDatagramConnector direct = new(null);
        UdpTunnelRecordingConnector tunnels = new();
        List<Uri> askedFor = [];
        EndpointProxySelector unusable = (Uri url, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            askedFor.Add(url);
            proxy = null;
            failure = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "Unsupported proxy");
            return false;
        };

        DatagramOpenResult result = await new ProxySelectingDatagramConnector(direct, tunnels, unusable).OpenAsync("2001:db8::53", 8853, TestContext.CancellationToken);

        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual("The proxy for the DNS-over-QUIC server 2001:db8::53 cannot be used", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { new Uri("https://[2001:db8::53]:8853/") }, askedFor);
        Assert.IsEmpty(tunnels.Targets);
        Assert.IsEmpty(direct.Opens);
    }

    [TestMethod]
    public async Task OpenAsync_NoProxySelected_OpensTheChannelDirectly()
    {
        FakeDatagramConnector direct = new(null);
        UdpTunnelRecordingConnector tunnels = new();

        _ = await new ProxySelectingDatagramConnector(direct, tunnels, EndpointProxySelection.Always(null)).OpenAsync("doq.example", 853, TestContext.CancellationToken);

        Assert.AreEqual(("doq.example", 853), direct.Opens.Single());
        Assert.IsEmpty(tunnels.Targets);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Socks5)]
    public async Task ResolverOver_ProxyThatDoesNotAnswer_FindsNothingAndReachesForTheProxyOnly(ProxyKind kind)
    {
        DialedAddressRecorder dialer = new();
        FixedDnsResolver curlResolver = new(IPAddress.Parse("192.0.2.53"));
        IDnsResolver resolver = new DnsOverQuicResolverHook(new DnsOverQuicServer("doq.example")) { Dialer = dialer }
            .ResolverOver(curlResolver, new ResolverHookServices(CertificateCheckHooks.None, EndpointProxySelection.Always(ProxyOf(kind))));

        IReadOnlyList<IPAddress> addresses = await resolver.ResolveAsync("api.example.test", TestContext.CancellationToken);

        Assert.IsEmpty(addresses);
        CollectionAssert.AreEqual(new[] { new IPEndPoint(IPAddress.Loopback, 1080) }, dialer.Dialled);
        Assert.AreEqual(0, curlResolver.LookupCount, "the server's name was not looked up, so no direct channel was opened");
    }

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Http10)]
    [DataRow(ProxyKind.Https)]
    public async Task ResolverOver_HttpProxyBehindAPreProxy_ReachesForThePreProxyOnly(ProxyKind kind)
    {
        // BL-7107, ADR-1720: the HTTP proxy never sees the client's own address, which --preproxy was given to hide.
        DialedAddressRecorder dialer = new();
        FixedDnsResolver curlResolver = new(IPAddress.Parse("192.0.2.53"));
        IDnsResolver resolver = new DnsOverQuicResolverHook(new DnsOverQuicServer("doq.example"))
        {
            Dialer = dialer,
            ProxyAccess = new EncryptedDnsProxyAccess(new TlsClientOptions(), new ProxyEndpoint(ProxyKind.Socks5, "127.0.0.1", 1091, null)),
        }.ResolverOver(curlResolver, new ResolverHookServices(CertificateCheckHooks.None, EndpointProxySelection.Always(ProxyOf(kind))));

        IReadOnlyList<IPAddress> addresses = await resolver.ResolveAsync("api.example.test", TestContext.CancellationToken);

        Assert.IsEmpty(addresses);
        CollectionAssert.AreEqual(new[] { new IPEndPoint(IPAddress.Loopback, 1091) }, dialer.Dialled);
        Assert.AreEqual(0, curlResolver.LookupCount, "the server's name was not looked up, so no direct channel was opened");
    }

    private static ProxyEndpoint ProxyOf(ProxyKind kind) => new(kind, "127.0.0.1", 1080, null);

    /// <summary>Records each UDP tunnel asked for and refuses it.</summary>
    private sealed class UdpTunnelRecordingConnector : IConnector
    {
        public List<ConnectTarget> Targets { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new AssertFailedException("DNS over QUIC opens no TCP connection of its own.");

        public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Targets.Add(target);
            return ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "refused"));
        }
    }
}
