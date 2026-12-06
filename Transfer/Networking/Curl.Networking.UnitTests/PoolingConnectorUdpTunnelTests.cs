using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins that <see cref="PoolingConnector.OpenUdpTunnelAsync" /> asks the inner connector for every CONNECT-UDP tunnel
/// (BL-6468) and pools none, as a datagram channel is never shared.
/// </summary>
[TestClass]
public sealed class PoolingConnectorUdpTunnelTests
{
    [TestMethod]
    public async Task OpenUdpTunnelAsync_AsksTheInnerConnectorEveryTime()
    {
        TunnelRecordingConnector inner = new();
        await using PoolingConnector pool = new(inner, TimeProvider.System);
        ConnectTarget target = new("coap.test", 5683, UseTls: false) { Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.test", 3128, null) };

        DatagramOpenResult first = await pool.OpenUdpTunnelAsync(target, CancellationToken.None);
        DatagramOpenResult second = await pool.OpenUdpTunnelAsync(target, CancellationToken.None);

        Assert.AreSame(inner.Result, first);
        Assert.AreSame(inner.Result, second);
        Assert.HasCount(2, inner.Targets);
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
