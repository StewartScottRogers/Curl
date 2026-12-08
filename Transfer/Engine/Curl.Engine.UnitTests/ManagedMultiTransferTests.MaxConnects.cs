using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// The multi handle's <c>CURLMOPT_MAXCONNECTS</c>: once a transfer ends, the multi handle's oldest idle connections
/// beyond the cap are closed (BL-2468, ADR-0605); the cap 0 is sized from the transfers, in <c>MultiIdleConnectionLimitTests</c> (BL-6544).
/// </summary>
public sealed partial class ManagedMultiTransferTests
{
    [TestMethod]
    public async Task PerformAsync_MaxConnectsOneAndTwoTransfersEnded_LeavesOnlyTheNewestIdleConnection()
    {
        await using ManagedCurlEngine engine = new();
        IMultiTransfer multi = engine.CreateMulti();
        List<QueuedConnection> connections = await OpenIdleConnectionsAsync(engine, multi, 2);
        multi.Options = new MultiOptions { MaxConnects = 1 };
        ControlledEasyTransfer first = new(), second = new();
        multi.Add(first);
        multi.Add(second);
        await multi.PerformAsync(CancellationToken.None);

        first.Finish(CurlCode.Ok);
        second.Finish(CurlCode.Ok);
        await multi.PerformAsync(CancellationToken.None);
        bool[] closed = [.. connections.Select(connection => connection.IsDisposed)];
        await multi.DisposeAsync();

        Assert.IsTrue(closed[0]);
        Assert.IsFalse(closed[1]);
    }

    [TestMethod]
    public async Task PerformAsync_TransferStillRunning_ClosesNoIdleConnection()
    {
        await using ManagedCurlEngine engine = new();
        IMultiTransfer multi = engine.CreateMulti();
        List<QueuedConnection> connections = await OpenIdleConnectionsAsync(engine, multi, 1);
        multi.Options = new MultiOptions { MaxConnects = 1 };
        multi.Add(new ControlledEasyTransfer());

        await multi.PerformAsync(CancellationToken.None);
        bool closed = connections[0].IsDisposed;
        await multi.DisposeAsync();

        Assert.IsFalse(closed);
        Assert.IsTrue(connections[0].IsDisposed);
    }

    /// <summary>Opens <paramref name="count" /> connections through the multi handle's pool, one host each, and hands each back idle, oldest first.</summary>
    internal static async Task<List<QueuedConnection>> OpenIdleConnectionsAsync(ManagedCurlEngine engine, IMultiTransfer multi, int count)
    {
        List<QueuedConnection> opened = [];
        Assert.IsTrue(engine.Shared.MultiCaches.TryGetValue((ManagedMultiTransfer)multi, out ManagedEngineSharedState? caches));
        PoolingConnector pool = new(new NewConnectionConnector(opened), caches.Connections, configuration: null);
        for (int index = 0; index < count; index++)
        {
            ConnectResult result = await pool.ConnectAsync(new ConnectTarget($"h{index}.example", 80, false) { PoolScheme = "http" }, CancellationToken.None);
            result.Connection!.MarkReusable();
            await result.Connection.DisposeAsync();
        }

        return opened;
    }

    /// <summary>Gives a new <see cref="QueuedConnection" /> for every connect and keeps each one.</summary>
    internal sealed class NewConnectionConnector(List<QueuedConnection> opened) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            QueuedConnection connection = new();
            opened.Add(connection);
            return ValueTask.FromResult(ConnectResult.Connected(connection));
        }
    }
}
