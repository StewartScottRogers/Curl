using Curl.Api.Callbacks;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins that each connector the engine wraps curl's connector in hands a CONNECT-UDP tunnel request
/// (<see cref="IConnector.OpenUdpTunnelAsync" />, BL-6468) to the connector it wraps and gives back its result unchanged,
/// so an extension's UDP protocol reaches an HTTP proxy through the whole chain.
/// </summary>
[TestClass]
public sealed class UdpTunnelForwardingConnectorTests
{
    private static readonly ConnectTarget Target = new("coap.test", 5683, UseTls: false) { Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.test", 3128, null) };

    [TestMethod]
    public async Task OpenUdpTunnelAsync_EndPointRecordingConnector_ForwardsToTheWrappedConnector()
    {
        TunnelRecordingConnector inner = new();

        DatagramOpenResult result = await new EndPointRecordingConnector(inner, new ConnectionEndPointRecorder()).OpenUdpTunnelAsync(Target, CancellationToken.None);

        Assert.AreSame(inner.Result, result);
        Assert.AreSame(Target, inner.Targets.Single());
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_PrerequestConnector_ForwardsWithoutAskingTheCallback()
    {
        TunnelRecordingConnector inner = new();
        int asked = 0;

        DatagramOpenResult result = await new PrerequestConnector(inner, (_, _, _, _) =>
        {
            asked++;
            return PrerequestResult.Abort;
        }).OpenUdpTunnelAsync(Target, CancellationToken.None);

        Assert.AreSame(inner.Result, result);
        Assert.AreSame(Target, inner.Targets.Single());
        Assert.AreEqual(0, asked);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_SocketCallbackConnector_ForwardsToTheInnerConnector()
    {
        TunnelRecordingConnector inner = new();
        ManagedEngineSharedState shared = new(TimeProvider.System, _ => string.Empty);
        IConnector connector = SocketCallbackConnector.Over(inner, new EasyCallbackOptions { CloseSocket = _ => 0 }, shared);

        DatagramOpenResult result = await connector.OpenUdpTunnelAsync(Target, CancellationToken.None);

        Assert.IsInstanceOfType<SocketCallbackConnector>(connector);
        Assert.AreSame(inner.Result, result);
        Assert.AreSame(Target, inner.Targets.Single());
    }

    /// <summary>Records each CONNECT-UDP tunnel asked for and gives one failed result.</summary>
    private sealed class TunnelRecordingConnector : IConnector
    {
        public DatagramOpenResult Result { get; } = DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "CONNECT-UDP tunnel failed, response 403");

        public List<ConnectTarget> Targets { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Targets.Add(target);
            return ValueTask.FromResult(Result);
        }
    }
}
