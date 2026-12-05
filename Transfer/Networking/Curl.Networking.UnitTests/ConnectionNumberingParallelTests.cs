using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins that a <c>-Z</c> run over HTTP/2 numbers its connections as curl does, 0, 1, 2, 3, because a transfer that
/// joins a connection another opened takes no connection number (BL-6249; measured on curl 8.18.0 with nghttp2).
/// </summary>
[TestClass]
public sealed class ConnectionNumberingParallelTests
{
    private const int StreamsPerConnection = 8;
    private const int Transfers = 30;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ConnectAsync_ForThirtyTransfersOnConnectionsOfEightStreams_NumbersFourConnections0To3()
    {
        OpeningConnector inner = new();
        await using PoolingConnector pool = new(inner, new ManualTimeProvider()) { WaitsForMultiplexing = true };
        List<ConnectResult> results = [];

        Diagnostics.Arrange("transfers, streams per connection", $"{Transfers}, {StreamsPerConnection}");

        for (int transfer = 0; transfer < Transfers; transfer++)
        {
            ConnectResult result = await pool.ConnectAsync(Target(), CancellationToken.None);
            if (!result.IsReused)
            {
                Assert.IsTrue(result.Connection!.TryHoldSession(new EightStreamSession()));
            }

            results.Add(result);
        }

        long[] opened = [.. results.Where(result => !result.IsReused).Select(result => result.ConnectionNumber)];
        Diagnostics.Act("numbers of the connections opened", string.Join(", ", opened));
        Diagnostics.Assert("connections opened", "0, 1, 2, 3", string.Join(", ", opened));
        CollectionAssert.AreEqual(new long[] { 0, 1, 2, 3 }, opened);
        Assert.HasCount(4, inner.Opened);
    }

    [TestMethod]
    public async Task ConnectAsync_ForATransferThatJoinsAConnection_GivesItTheNumberOfTheConnectionItJoined()
    {
        OpeningConnector inner = new();
        await using PoolingConnector pool = new(inner, new ManualTimeProvider());
        ConnectResult first = await pool.ConnectAsync(Target(), CancellationToken.None);
        Assert.IsTrue(first.Connection!.TryHoldSession(new EightStreamSession()));

        ConnectResult joined = await pool.ConnectAsync(Target(), CancellationToken.None);
        long next = pool.ConnectionNumbers.NumberNextConnection();

        Diagnostics.Act("joined number, next number", $"{joined.ConnectionNumber}, {next}");
        Assert.IsTrue(joined.IsReused);
        Assert.AreEqual(0L, joined.ConnectionNumber);
        Assert.AreEqual(1L, next);
    }

    private static ConnectTarget Target() =>
        new("origin.example", 80, UseTls: false) { PoolScheme = "http" };

    private sealed class EightStreamSession : IConnectionSession
    {
        public int? ConcurrentTransferLimit => StreamsPerConnection;

        public ValueTask ShutDownAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    private sealed class OpeningConnector : IConnector
    {
        public List<ScriptedConnection> Opened { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            ScriptedConnection connection = new([]);
            Opened.Add(connection);
            return ValueTask.FromResult(ConnectResult.Connected(connection, new ConnectTimings(1, null, 1, null)));
        }
    }
}
