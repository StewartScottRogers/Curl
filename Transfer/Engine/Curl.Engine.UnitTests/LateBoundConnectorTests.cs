using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins <see cref="LateBoundConnector" /> (BL-6726): before a connector is bound every member refuses, and after
/// <see cref="LateBoundConnector.Bind" /> each one goes to the bound connector.
/// </summary>
[TestClass]
public sealed class LateBoundConnectorTests
{
    private static readonly ConnectTarget Target = new("bound.test", 443, true);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void ConnectAsync_BeforeAnyConnectorIsBound_Throws()
    {
        LateBoundConnector connector = new();

        _ = Assert.ThrowsExactly<InvalidOperationException>(() => connector.ConnectAsync(Target, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task EveryMember_AfterBind_GoesToTheBoundConnector()
    {
        RecordingConnector bound = new();
        LateBoundConnector connector = new();
        connector.Bind(bound);

        _ = await connector.ConnectAsync(Target, TestContext.CancellationToken);
        _ = await connector.ConnectMultiplexedAsync(Target, TestContext.CancellationToken);
        _ = await connector.ConnectMultiplexedSessionAsync(Target, _ => throw new AssertFailedException("No session is opened."), TestContext.CancellationToken);
        _ = await connector.OpenUdpTunnelAsync(Target, TestContext.CancellationToken);

        CollectionAssert.AreEqual(new[] { "connect", "multiplexed", "session", "udp-tunnel" }, bound.Calls);
        Assert.AreSame(bound.HttpOverTlsApplicationProtocols, connector.HttpOverTlsApplicationProtocols);
    }

    private sealed class RecordingConnector : IConnector
    {
        public List<string> Calls { get; } = [];

        public IReadOnlyList<string> HttpOverTlsApplicationProtocols { get; } = ["h2", "http/1.1"];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            Recorded("connect", ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        public ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            Recorded("multiplexed", MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken) =>
            Recorded("session", ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            Recorded("udp-tunnel", DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        private ValueTask<T> Recorded<T>(string call, T result)
        {
            Calls.Add(call);
            return ValueTask.FromResult(result);
        }
    }
}
