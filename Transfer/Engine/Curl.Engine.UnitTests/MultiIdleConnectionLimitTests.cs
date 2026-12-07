using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// A multi handle's idle connection cache when <c>CURLMOPT_MAXCONNECTS</c> is 0, as libcurl 8.23.0's
/// <c>cpool_conn_now_idle</c> sizes it: twice the attached transfers, closing only a connection idle for a second
/// or more (BL-6544).
/// </summary>
[TestClass]
public sealed class MultiIdleConnectionLimitTests
{
    [TestMethod]
    [DataRow(1, 3)]
    [DataRow(2, 1)]
    [DataRow(3, 0)]
    public async Task PerformAsync_MaxConnectsZeroAndFiveOldIdleConnections_KeepsTwoForEachTransferInTheHandle(int transfers, int expectedClosed)
    {
        ManualClock clock = new();
        await using ManagedCurlEngine engine = new(clock, null);
        IMultiTransfer multi = engine.CreateMulti();
        List<QueuedConnection> connections = await ManagedMultiTransferTests.OpenIdleConnectionsAsync(engine, multi, 5);
        clock.Advance(TimeSpan.FromSeconds(2));

        bool[] closed = await FinishOneOfAsync(multi, connections, transfers);

        Assert.AreEqual(expectedClosed, closed.Count(isClosed => isClosed));
        CollectionAssert.AreEqual(Enumerable.Range(0, 5).Select(index => index < expectedClosed).ToArray(), closed);
    }

    [TestMethod]
    [DataRow(0, 0)]
    [DataRow(999, 0)]
    [DataRow(1000, 3)]
    public async Task PerformAsync_MaxConnectsZeroAndFiveIdleConnections_ClosesNoneIdleForLessThanASecond(int idleMilliseconds, int expectedClosed)
    {
        ManualClock clock = new();
        await using ManagedCurlEngine engine = new(clock, null);
        IMultiTransfer multi = engine.CreateMulti();
        List<QueuedConnection> connections = await ManagedMultiTransferTests.OpenIdleConnectionsAsync(engine, multi, 5);
        clock.Advance(TimeSpan.FromMilliseconds(idleMilliseconds));

        bool[] closed = await FinishOneOfAsync(multi, connections, 1);

        Assert.AreEqual(expectedClosed, closed.Count(isClosed => isClosed));
    }

    [TestMethod]
    public async Task PerformAsync_MaxConnectsZeroAndTwoOldIdleConnectionsBeyondTheLimitAmongYoungOnes_ClosesOnlyTheOldOnes()
    {
        ManualClock clock = new();
        await using ManagedCurlEngine engine = new(clock, null);
        IMultiTransfer multi = engine.CreateMulti();
        List<QueuedConnection> connections = await ManagedMultiTransferTests.OpenIdleConnectionsAsync(engine, multi, 2);
        clock.Advance(TimeSpan.FromSeconds(1));
        connections.AddRange(await OpenMoreIdleConnectionsAsync(engine, multi, 3));

        bool[] closed = await FinishOneOfAsync(multi, connections, 1);

        CollectionAssert.AreEqual(new[] { true, true, false, false, false }, closed);
    }

    [TestMethod]
    public async Task PerformAsync_MaxConnectsSetAndFiveIdleConnectionsJustOpened_ClosesBeyondItAtAnyAge()
    {
        ManualClock clock = new();
        await using ManagedCurlEngine engine = new(clock, null);
        IMultiTransfer multi = engine.CreateMulti();
        List<QueuedConnection> connections = await ManagedMultiTransferTests.OpenIdleConnectionsAsync(engine, multi, 5);
        multi.Options = new MultiOptions { MaxConnects = 3 };

        bool[] closed = await FinishOneOfAsync(multi, connections, 1);

        CollectionAssert.AreEqual(new[] { true, true, false, false, false }, closed);
    }

    /// <summary>Adds <paramref name="transfers" /> transfers, ends the first, and says which of <paramref name="connections" /> are closed.</summary>
    private static async Task<bool[]> FinishOneOfAsync(IMultiTransfer multi, List<QueuedConnection> connections, int transfers)
    {
        ManagedMultiTransferTests.ControlledEasyTransfer[] added = [.. Enumerable.Range(0, transfers).Select(_ => new ManagedMultiTransferTests.ControlledEasyTransfer())];
        foreach (ManagedMultiTransferTests.ControlledEasyTransfer transfer in added)
        {
            multi.Add(transfer);
        }

        await multi.PerformAsync(CancellationToken.None);
        added[0].Finish(CurlCode.Ok);
        await multi.PerformAsync(CancellationToken.None);
        bool[] closed = [.. connections.Select(connection => connection.IsDisposed)];
        await multi.DisposeAsync();
        return closed;
    }

    /// <summary>Opens <paramref name="count" /> more idle connections, to hosts the first ones did not use.</summary>
    private static async Task<List<QueuedConnection>> OpenMoreIdleConnectionsAsync(ManagedCurlEngine engine, IMultiTransfer multi, int count)
    {
        List<QueuedConnection> opened = [];
        Assert.IsTrue(engine.Shared.MultiCaches.TryGetValue((ManagedMultiTransfer)multi, out ManagedEngineSharedState? caches));
        PoolingConnector pool = new(new ManagedMultiTransferTests.NewConnectionConnector(opened), caches.Connections, configuration: null);
        for (int index = 0; index < count; index++)
        {
            ConnectResult result = await pool.ConnectAsync(new ConnectTarget($"young{index}.example", 80, false) { PoolScheme = "http" }, CancellationToken.None);
            result.Connection!.MarkReusable();
            await result.Connection.DisposeAsync();
        }

        return opened;
    }

    /// <summary>A clock that moves only when a test advances it.</summary>
    private sealed class ManualClock : TimeProvider
    {
        private long ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks;

        public void Advance(TimeSpan duration) => ticks += duration.Ticks;
    }
}
