using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Resolution;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns.DnsOverTls;

/// <summary>
/// A <c>--dns-over-tls</c> lookup goes through the proxy the transfer's options select for the server, and never
/// directly when that proxy cannot be used or does not answer (BL-7094, ADR-1716).
/// </summary>
[TestClass]
public sealed class DnsOverTlsProxyTests
{
    public TestContext TestContext { get; set; } = null!;

    private static readonly IPAddress ServerAddress = IPAddress.Parse("192.0.2.53");
    private static readonly IPEndPoint ProxyEndPoint = new(IPAddress.Loopback, 1080);
    private static X509Certificate2 s_certificate = null!;

    [ClassInitialize]
    public static void CreateCertificate(TestContext context)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 created = new CertificateRequest("CN=dot.example", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        s_certificate = Curl.Testing.TestServerCertificateKeys.Persist(created);
    }

    [ClassCleanup]
    public static void DisposeCertificate() => s_certificate.Dispose();

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    [DataRow(ProxyKind.Socks5, "192.0.2.53:853")]
    [DataRow(ProxyKind.Socks5Hostname, "dot.example:853")]
    [DataRow(ProxyKind.Http, "CONNECT dot.example:853 HTTP/1.1")]
    public async Task ResolveAsync_ProxySelected_DialsOnlyTheProxyAndAsksTheServerThroughItsTunnel(ProxyKind kind, string tunnel)
    {
        DotServerDialer dialer = new(s_certificate) { OpenTunnel = kind == ProxyKind.Http ? DotServerDialer.OpenHttpTunnelAsync : DotServerDialer.OpenSocks5TunnelAsync };

        IReadOnlyList<IPAddress> addresses = await ResolverThrough(EndpointProxySelection.Always(ProxyOf(kind)), dialer).ResolveAsync("api.example.test", TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { IPAddress.Parse("192.0.2.1") }, addresses.ToArray());
        CollectionAssert.AreEqual(new[] { ProxyEndPoint }, dialer.Dialled);
        CollectionAssert.AreEqual(new[] { tunnel }, dialer.Tunnels);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task ResolveAsync_ACheckRefusesTheServerBehindTheProxy_SendsNoQueryAndGaveTheCheckTheServersPort()
    {
        DotServerDialer dialer = new(s_certificate) { OpenTunnel = DotServerDialer.OpenSocks5TunnelAsync };
        RefusingCheck check = new();
        CertificateCheckHooks checks = CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => check]);

        IReadOnlyList<IPAddress> addresses = await ResolverThrough(EndpointProxySelection.Always(ProxyOf(ProxyKind.Socks5)), dialer, checks).ResolveAsync("api.example.test", TestContext.CancellationToken);

        Assert.IsEmpty(addresses);
        CollectionAssert.AreEqual(new[] { ("dot.example", (int?)853, 1) }, check.Given);
        CollectionAssert.AreEqual(new[] { ProxyEndPoint }, dialer.Dialled);
        Assert.AreEqual(0, await dialer.Served.Single());
    }

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Https)]
    [DataRow(ProxyKind.Socks4)]
    [DataRow(ProxyKind.Socks5)]
    public async Task ResolveAsync_ProxyThatDoesNotAnswer_FindsNothingAndDialsNothingElse(ProxyKind kind)
    {
        DialedAddressRecorder dialer = new();

        IReadOnlyList<IPAddress> addresses = await ResolverThrough(EndpointProxySelection.Always(ProxyOf(kind)), dialer).ResolveAsync("api.example.test", TestContext.CancellationToken);

        Assert.IsEmpty(addresses);
        CollectionAssert.AreEqual(new[] { ProxyEndPoint }, dialer.Dialled);
    }

    [TestMethod]
    public async Task ResolveAsync_ProxyThatCannotBeUsed_FindsNothingAndDialsNothing()
    {
        DialedAddressRecorder dialer = new();
        List<Uri> askedFor = [];
        EndpointProxySelector unusable = (Uri url, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            askedFor.Add(url);
            proxy = null;
            failure = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "Unsupported proxy");
            return false;
        };

        IReadOnlyList<IPAddress> addresses = await ResolverThrough(unusable, dialer).ResolveAsync("api.example.test", TestContext.CancellationToken);

        Assert.IsEmpty(addresses);
        Assert.IsEmpty(dialer.Dialled);
        CollectionAssert.AreEqual(new[] { new Uri("https://dot.example:853/") }, askedFor);
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task ResolveAsync_NoProxySelected_DialsTheServer()
    {
        DotServerDialer dialer = new(s_certificate);

        IReadOnlyList<IPAddress> addresses = await ResolverThrough(EndpointProxySelection.Always(null), dialer).ResolveAsync("api.example.test", TestContext.CancellationToken);

        Assert.HasCount(1, addresses);
        CollectionAssert.AreEqual(new[] { new IPEndPoint(ServerAddress, 853) }, dialer.Dialled);
    }

    private static ProxyEndpoint ProxyOf(ProxyKind kind) => new(kind, "127.0.0.1", ProxyEndPoint.Port, null);

    private static IDnsResolver ResolverThrough(EndpointProxySelector selectProxy, ITcpDialer dialer, CertificateCheckHooks? checks = null) =>
        new DnsOverTlsResolverHook(new DnsOverTlsServer("dot.example"), new TlsClientOptions(Insecure: true)) { Dialer = dialer }
            .ResolverOver(new FixedDnsResolver(ServerAddress), new ResolverHookServices(checks ?? CertificateCheckHooks.None, selectProxy));

    // Refuses every server and records the host, the port and the number of certificates it was given.
    private sealed class RefusingCheck : ICertificateCheckHook
    {
        public List<(string Host, int? Port, int Certificates)> Given { get; } = [];

        public ExtensionOption Option { get; } = new("example-check", ExtensionOptionArgument.None, "Check the chain");

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken)
        {
            Given.Add((host, port, peerCertificates.Count));
            return ValueTask.FromResult<string?>("no TLSA record matches");
        }
    }
}
