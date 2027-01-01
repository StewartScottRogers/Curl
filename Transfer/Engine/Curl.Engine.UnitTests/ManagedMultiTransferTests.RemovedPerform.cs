using System.Net;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

public sealed partial class ManagedMultiTransferTests
{
    /// <summary>
    /// <c>curl_multi_remove_handle</c> then <c>curl_easy_cleanup</c> is how <c>Curl.Api</c> cancels a transfer: the
    /// cleanup ends only once the removed perform has let its connection go, so the caller's next request never races it.
    /// </summary>
    [TestMethod]
    public async Task DisposeAsync_TransferRemovedWhileItsConnectionIsStillClosing_WaitsUntilItIsClosed()
    {
        SlowClosingDialer dialer = new();
        await using ManagedCurlEngine engine = EngineOver(dialer);
        await using IMultiTransfer multi = engine.CreateMulti();
        IEasyTransfer easy = EasyTo(engine);
        multi.Add(easy);
        await multi.PerformAsync(CancellationToken.None);
        await dialer.Connection.Requested.Task.WaitAsync(LongestSocketWait);

        multi.Remove(easy);
        Task disposed = easy.DisposeAsync().AsTask();
        await dialer.Connection.Closing.Task.WaitAsync(LongestSocketWait);
        bool disposedBeforeClosed = disposed.IsCompleted;
        dialer.Connection.Closed.SetResult();
        await disposed.WaitAsync(LongestSocketWait);

        Assert.IsFalse(disposedBeforeClosed);
    }

    private sealed class SlowClosingDialer : ITcpDialer
    {
        public SlowClosingConnection Connection { get; } = new();

        public ITcpDialer PublishingSocketsTo(Action<nint> socketCreated) => this;

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken) =>
            ValueTask.FromResult(new DialedTcpConnection(Connection, new IPEndPoint(IPAddress.Loopback, 50000)));

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    /// <summary>A connection that takes the request, never answers, and stays closing until <see cref="Closed" /> is set.</summary>
    private sealed class SlowClosingConnection : IConnection
    {
        public TaskCompletionSource Requested { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Closing { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Closed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => new IPEndPoint(IPAddress.Loopback, 9000);

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            Requested.TrySetResult();
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public async ValueTask DisposeAsync()
        {
            Closing.TrySetResult();
            await Closed.Task;
        }
    }
}
