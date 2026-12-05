using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins that <see cref="PoolingConnector" /> shares a connection only once its session's limit is
/// settled (<see cref="IConnectionSession.ConcurrentTransferLimitSettled" />): curl 8.18.0 lets
/// <c>-Z</c> transfers waiting to multiplex join an HTTP/2 connection only after the server's
/// SETTINGS, so none opens a stream past its MAX_CONCURRENT_STREAMS (STD-274, BL-6234).
/// </summary>
[TestClass]
public sealed class PoolingConnectorSettledLimitTests
{
    private readonly H2Connector _inner = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ConnectAsync_WaitingForMultiplexing_WaitsUntilTheSessionsLimitIsSettledAndThenHonoursIt()
    {
        await using var pool = new PoolingConnector(_inner, new ManualTimeProvider()) { WaitsForMultiplexing = true };
        var first = await pool.ConnectAsync(Target(), CancellationToken.None);
        var session = new UnsettledSession(limit: 2);
        first.Connection!.TryHoldSession(session);
        var events = new RecordingTransferEvents();
        var second = pool.ConnectAsync(Target(), CancellationToken.None).AsTask();
        var third = pool.ConnectAsync(Target() with { Events = events }, CancellationToken.None).AsTask();
        bool waitedBeforeSettled = !second.IsCompleted && !third.IsCompleted;

        Diagnostics.Arrange("session limit once settled", 2);
        session.Settle();
        var shared = await second;
        var opened = await third;

        Diagnostics.Act("waited before settled; second reused; third reused", string.Join(", ", waitedBeforeSettled, shared.IsReused, opened.IsReused));
        Diagnostics.Assert("connections opened", 2, _inner.Opened);
        Assert.IsTrue(waitedBeforeSettled, "no transfer may share the connection before the server's limit is known");
        Assert.IsTrue(shared.IsReused);
        Assert.AreEqual(0L, shared.ConnectionNumber);
        Assert.IsFalse(opened.IsReused);
        Assert.AreEqual(1L, opened.ConnectionNumber);
        CollectionAssert.AreEqual(new[] { "MAX_CONCURRENT_STREAMS reached, skip (2)" }, events.Info);
    }

    [TestMethod]
    public async Task ConnectAsync_WithoutWaitingForMultiplexing_OpensItsOwnBesideAnUnsettledSession()
    {
        await using var pool = new PoolingConnector(_inner, new ManualTimeProvider());
        var first = await pool.ConnectAsync(Target(), CancellationToken.None);
        first.Connection!.TryHoldSession(new UnsettledSession(limit: 100));

        Diagnostics.Arrange("session", "limit 100, not settled");

        var second = await pool.ConnectAsync(Target(), CancellationToken.None);

        Diagnostics.Act("second is reused", second.IsReused);
        Diagnostics.Assert("connections opened", 2, _inner.Opened);
        Assert.IsFalse(second.IsReused);
        Assert.AreEqual(2, _inner.Opened);
    }

    private static ConnectTarget Target() => new("origin.example", 443, true) { PoolScheme = "https" };

    /// <summary>A session that carries up to <paramref name="limit" /> transfers once <see cref="Settle" /> is called.</summary>
    private sealed class UnsettledSession(int limit) : IConnectionSession
    {
        private readonly TaskCompletionSource settled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int? ConcurrentTransferLimit => limit;

        public Task ConcurrentTransferLimitSettled => settled.Task;

        public void Settle() => settled.SetResult();

        public ValueTask ShutDownAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    /// <summary>Opens a <see cref="ScriptedConnection" /> that agreed <c>h2</c> for every call.</summary>
    private sealed class H2Connector : IConnector
    {
        public int Opened { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Opened++;
            return ValueTask.FromResult(ConnectResult.Connected(new ScriptedConnection([]), new ConnectTimings(1, null, 1, null), applicationProtocol: "h2"));
        }
    }
}
