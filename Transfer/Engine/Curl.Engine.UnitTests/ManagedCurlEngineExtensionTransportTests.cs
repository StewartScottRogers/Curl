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
