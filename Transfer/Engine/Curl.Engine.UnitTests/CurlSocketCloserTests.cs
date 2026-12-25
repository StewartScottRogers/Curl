using System.Net;
using Curl.Api.Callbacks;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

[TestClass]
public sealed class CurlSocketCloserTests
{
    [TestMethod]
    public void Close_NoCallback_DisposesTheOwnedSocketOnce()
    {
        List<string> calls = [];
        CurlSocketCloser closer = new(new CurlSocket(5), close: null, new RecordingDisposable(calls));

        closer.Close();
        closer.Close();

        CollectionAssert.AreEqual(new[] { "dispose" }, calls);
    }

    [TestMethod]
    public void Close_CalledTwice_CallsTheCallbackOnceAndLeavesTheSocketToIt()
    {
        List<string> calls = [];
        CurlSocketCloser closer = new(new CurlSocket(5), socket => { calls.Add($"close {socket.Handle}"); return 0; }, ownedSocket: new RecordingDisposable(calls));

        closer.Close();
        closer.Close();

        CollectionAssert.AreEqual(new[] { "close 5" }, calls);
    }

    // The connection uses the socket by its number, which must still be that socket's (BL-7216).
    [TestMethod]
    public async Task DisposeAsync_WithACallback_EndsTheConnectionBeforeTheCallbackClosesTheSocket()
    {
        List<string> calls = [];
        CurlSocketCloser closer = new(new CurlSocket(5), socket => { calls.Add($"close {socket.Handle}"); return 0; });
        SocketCallbackConnection connection = new(new RecordingConnection(calls, failure: null), closer);

        await connection.DisposeAsync();
        await connection.DisposeAsync();

        CollectionAssert.AreEqual(new[] { "connection closed", "close 5", "connection closed" }, calls);
    }

    [TestMethod]
    public async Task DisposeAsync_WhenClosingTheConnectionFails_StillClosesTheEnginesSocket()
    {
        List<string> calls = [];
        IOException failure = new("close failed");
        CurlSocketCloser closer = new(new CurlSocket(5), close: null, new RecordingDisposable(calls));
        SocketCallbackConnection connection = new(new RecordingConnection(calls, failure), closer);

        Assert.AreSame(failure, await Assert.ThrowsExactlyAsync<IOException>(() => connection.DisposeAsync().AsTask()));

        CollectionAssert.AreEqual(new[] { "connection closed", "dispose" }, calls);
    }

    private sealed class RecordingConnection(List<string> calls, Exception? failure) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync()
        {
            calls.Add("connection closed");
            return failure is null ? ValueTask.CompletedTask : ValueTask.FromException(failure);
        }
    }

    private sealed class RecordingDisposable(List<string> calls) : IDisposable
    {
        public void Dispose() => calls.Add("dispose");
    }
}
