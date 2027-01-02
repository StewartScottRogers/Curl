using System.Net;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins that a transfer's extension hooks reach the managed engine's transports as <c>Curl.Console</c>'s network
/// composition puts them (BL-6726): the resolver hook answers the TCP connector's look-ups (ADR-1012), and QUIC opens
/// its channels through the connection hook's datagram connector (BL-4318). Every resolver and datagram connector is a
/// recording fake, so nothing is resolved or sent.
/// </summary>
[TestClass]
public sealed class ManagedCurlEngineExtensionTransportTests
{
    private const string Refused = "refused by the test";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task CreateTransports_WithAResolverHook_TheTcpConnectorLooksNamesUpThroughIt()
    {
        await using ManagedCurlEngine engine = new(null);
        RecordingResolver hookResolver = new();
        IDnsResolver? givenToHook = null;
        int resolverStarts = 0;
        EasyOptions options = new() { Callbacks = new() { ResolverStart = _ => { resolverStarts++; return 0; } } };

        CurlTransports transports = ManagedCurlEngine.CreateTransports(options, engine.Shared, new EngineExtensionHooks { ResolverOver = curl => { givenToHook = curl; return hookResolver; } });
        ConnectResult result = await transports.TcpConnector.ConnectAsync(new ConnectTarget("hook.example", 8080, false), TestContext.CancellationToken);

        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        CollectionAssert.Contains(hookResolver.Hosts, "hook.example");
        Assert.IsNotNull(givenToHook);
        Assert.AreEqual(1, resolverStarts);
    }

    [TestMethod]
    public async Task CreateTransports_WithAConnectionHooksDatagramConnector_QuicOpensItsChannelThroughIt()
    {
        await using ManagedCurlEngine engine = new(null);
        RecordingDatagramConnector hookConnector = new(CurlExitCode.CouldntConnect, Refused);
        IDatagramConnector? givenToHook = null;

        CurlTransports transports = ManagedCurlEngine.CreateTransports(new EasyOptions(), engine.Shared, new EngineExtensionHooks { DatagramConnectorOver = curl => { givenToHook = curl; return hookConnector; } });
        MultiplexedConnectResult result = await transports.TcpConnector.ConnectMultiplexedAsync(new ConnectTarget("127.0.0.1", 47261, true), TestContext.CancellationToken);

        Assert.IsNull(result.Connection);
        CollectionAssert.AreEqual(new[] { ("127.0.0.1", 47261) }, hookConnector.Opens);
        Assert.AreSame(transports.UdpDatagramConnector, givenToHook);
    }

    [TestMethod]
    public async Task CreateTransports_WithNoHooks_KeepsCurlsResolverAndDatagramConnector()
    {
        await using ManagedCurlEngine engine = new(null);

        CurlTransports transports = ManagedCurlEngine.CreateTransports(new EasyOptions(), engine.Shared, EngineExtensionHooks.None);

        Assert.IsInstanceOfType<Curl.Networking.UdpDatagramConnector>(transports.UdpDatagramConnector);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CreateTransports_UnderACertificateCheck_JudgesTheDohConnectionsAndLimitsSessionResumption(bool isCheckActive)
    {
        await using ManagedCurlEngine engine = new(null);
        RefusingConnector checking = new();
        EasyOptions options = new() { Network = new EasyNetworkOptions { DohUrl = "https://127.0.0.1:1/dns-query" } };
        EngineExtensionHooks hooks = isCheckActive
            ? new EngineExtensionHooks { CertificateCheckOptions = ["--mldsa-verify", ""], CertificateCheckingConnectorOver = _ => checking }
            : EngineExtensionHooks.None;

        CurlTransports transports = ManagedCurlEngine.CreateTransports(options, engine.Shared, hooks);
        Assert.AreEqual(isCheckActive, transports.TlsClientOptions.ResumesOnlyFtpControlSession);
        if (isCheckActive)
        {
            Assert.IsEmpty(await transports.DnsResolver.ResolveAsync("hook.example", TestContext.CancellationToken));
            Assert.IsNotEmpty(checking.Targets);
            Assert.IsTrue(checking.Targets.TrueForAll(target => target is { Host: "127.0.0.1", Port: 1, UseTls: true }));
        }
    }

    // ADR-1828 (BL-7238): the resolver's checks may differ from the transfer's, and the tunnel is lent before any connection.
    [TestMethod]
    public async Task CreateTransports_WithResolverChecksOfTheirOwn_JudgesTheDohConnectionsByThem()
    {
        await using ManagedCurlEngine engine = new(null);
        RefusingConnector resolverChecking = new();
        EasyOptions options = new() { Network = new EasyNetworkOptions { DohUrl = "https://127.0.0.1:1/dns-query" } };
        EngineExtensionHooks hooks = new() { CertificateCheckingConnectorOver = _ => throw new AssertFailedException("the transfer's checks"), ResolverCertificateCheckingConnectorOver = _ => resolverChecking };

        CurlTransports transports = ManagedCurlEngine.CreateTransports(options, engine.Shared, hooks);
        _ = await transports.DnsResolver.ResolveAsync("hook.example", TestContext.CancellationToken);

        Assert.IsNotEmpty(resolverChecking.Targets);
    }

    [TestMethod]
    public async Task PerformAsync_WithCertificateChecks_LendsThemTheTunnelBeforeTheTransferConnects()
    {
        int lent = 0;
        RefusingConnector tunnel = new();
        await using ManagedCurlEngine engine = new(null, _ => new EngineExtensionHooks
        {
            ConnectorOver = (_, _) => tunnel,
            LendTunnelToCertificateChecks = (_, _, _) => lent += tunnel.Targets.Count == 0 ? 1 : 100,
        });
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = "http://hook.example/" } };

        _ = await easy.PerformAsync(TestContext.CancellationToken);

        Assert.AreEqual(1, lent);
        Assert.IsNotEmpty(tunnel.Targets);
    }

    [TestMethod]
    public async Task PerformAsync_TftpWithARefusalNamingDatagramConnector_ReportsTheNamedFailure()
    {
        RecordingDatagramConnector naming = new(CurlExitCode.CouldntResolveHost, "Could not resolve host: hook.example (DNS resolver refused: --dane: no match)");
        await using ManagedCurlEngine engine = new(null, _ => new EngineExtensionHooks { ResolverRefusalNamingDatagramConnectorOver = _ => naming });
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = "tftp://hook.example/file" } };

        CurlCode code = await easy.PerformAsync(TestContext.CancellationToken);

        Assert.AreEqual(CurlCode.CouldntResolveHost, code);
        CollectionAssert.AreEqual(new[] { ("hook.example", 69) }, naming.Opens);
    }

    [TestMethod]
    public async Task PerformAsync_WithAResolverHook_TheTransfersConnectLooksTheHostUpThroughIt()
    {
        RecordingResolver hookResolver = new();
        await using ManagedCurlEngine engine = new(null, _ => new EngineExtensionHooks { ResolverOver = _ => hookResolver });
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = "http://hook.example:8080/" } };

        CurlCode code = await easy.PerformAsync(TestContext.CancellationToken);

        Assert.AreEqual(CurlCode.CouldntResolveHost, code);
        CollectionAssert.Contains(hookResolver.Hosts, "hook.example");
    }

    [TestMethod]
    public async Task PerformAsync_WithExtensionHooks_LendsThemAConnectorBoundToTheTransfersPool()
    {
        EngineExtensionTransfer? asked = null;
        await using ManagedCurlEngine engine = new(
            null,
            transfer =>
            {
                asked = transfer;
                _ = Assert.ThrowsExactly<InvalidOperationException>(() => transfer.Connector.HttpOverTlsApplicationProtocols);
                return EngineExtensionHooks.None;
            });
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = "unsupported-scheme://host/" } };

        _ = await easy.PerformAsync(TestContext.CancellationToken);

        Assert.IsNotNull(asked);
        Assert.IsNotEmpty(asked.Connector.HttpOverTlsApplicationProtocols);
    }

    // ADR-1815 (EXT-268): an extension's own request goes through the tunnel the transfer goes through.
    [TestMethod]
    public async Task PerformAsync_WithAConnectionHook_LendsTheExtensionsAConnectorThatGoesThroughIt()
    {
        EngineExtensionTransfer? asked = null;
        RefusingConnector tunnel = new();
        ITlsProvider? givenTls = null;
        await using ManagedCurlEngine engine = new(
            null,
            transfer =>
            {
                asked = transfer;
                return new EngineExtensionHooks { ExtensionRequestConnectorOver = (_, tls) => { givenTls = tls; return tunnel; } };
            });
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = "unsupported-scheme://host/" } };
        ConnectTarget tokenEndpoint = new("idp.example", 443, true);

        _ = await easy.PerformAsync(TestContext.CancellationToken);
        ConnectResult result = await asked!.Connector.ConnectAsync(tokenEndpoint, TestContext.CancellationToken);

        Assert.AreEqual(Refused, result.ErrorMessage);
        Assert.AreSame(tokenEndpoint, tunnel.Targets.Single());
        Assert.IsNotNull(givenTls);
    }

    // ADR-2064 (BL-7737): a hook that carries the transfer itself gets the connection hook's connector, even past one that
    // reaches one endpoint only and so leaves the extensions' own requests curl's.
    [TestMethod]
    public async Task PerformAsync_WithAOneEndpointConnectionHook_LendsItAsTheTransfersConnectorOnly()
    {
        EngineExtensionTransfer? asked = null;
        RefusingConnector pipe = new();
        await using ManagedCurlEngine engine = new(
            null,
            transfer =>
            {
                asked = transfer;
                return new EngineExtensionHooks { ConnectorOver = (_, _) => pipe, ExtensionRequestConnectorOver = (curls, _) => curls };
            });
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions { Network = new EasyNetworkOptions { Url = "unsupported-scheme://host/" } };
        ConnectTarget origin = new("origin.example", 80, false);

        _ = await easy.PerformAsync(TestContext.CancellationToken);
        _ = await asked!.TransferConnector.ConnectAsync(origin, TestContext.CancellationToken);

        Assert.AreSame(origin, pipe.Targets.Single());
        Assert.AreNotSame(asked.Connector, asked.TransferConnector);
    }

    /// <summary>A connector that records every target and connects none.</summary>
    private sealed class RefusingConnector : IConnector
    {
        public List<ConnectTarget> Targets { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            lock (Targets)
            {
                Targets.Add(target);
            }

            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, Refused));
        }
    }

    /// <summary>A resolver that records every host it is asked for and resolves none, so the connect fails with exit 6.</summary>
    private sealed class RecordingResolver : IDnsResolver
    {
        public List<string> Hosts { get; } = [];

        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken)
        {
            Hosts.Add(host);
            return ValueTask.FromResult<IReadOnlyList<IPAddress>>([]);
        }
    }
}
