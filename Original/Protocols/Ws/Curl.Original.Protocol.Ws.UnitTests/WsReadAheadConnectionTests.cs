using System.Net;
using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

[TestClass]
public sealed class WsReadAheadConnectionTests
{
    [TestMethod]
    public async Task ReadAsync_AfterReadingAhead_GivesTheHeldReadsInOrderSplitToTheBufferThenTheClose()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("abc"), Encoding.Latin1.GetBytes("de"));
        var receiving = new WsReadAheadConnection(connection);

        receiving.StartReadingAhead(CancellationToken.None);
        receiving.StopReadingAhead();

        Assert.AreEqual("ab", await ReadAsync(receiving, 2));
        Assert.AreEqual("c", await ReadAsync(receiving, 2));
        Assert.AreEqual("de", await ReadAsync(receiving, 2));
        Assert.AreEqual(string.Empty, await ReadAsync(receiving, 2));
        Assert.AreEqual(string.Empty, await ReadAsync(receiving, 2));
    }

    [TestMethod]
    public async Task ReadAsync_WithoutReadingAhead_ReadsTheConnection()
    {
        var receiving = new WsReadAheadConnection(new ScriptedConnection(Encoding.Latin1.GetBytes("xy")));

        Assert.AreEqual("xy", await ReadAsync(receiving, 16));
    }

    [TestMethod]
    public async Task ReadAsync_ReadAheadStillWaiting_WaitsForItAndGivesWhatItRead()
    {
        var connection = new GatedConnection();
        var receiving = new WsReadAheadConnection(connection);
        receiving.StartReadingAhead(CancellationToken.None);
        receiving.StopReadingAhead();

        Task<string> read = ReadAsync(receiving, 16);
        Assert.IsFalse(read.IsCompleted);
        connection.Gate.SetResult(Encoding.Latin1.GetBytes("late"));

        Assert.AreEqual("late", await read);
        Assert.AreEqual(1, connection.Reads);
    }

    [TestMethod]
    public async Task ReadAsync_ReadAheadFailed_ThrowsItsFailure()
    {
        var connection = new GatedConnection();
        var receiving = new WsReadAheadConnection(connection);
        receiving.StartReadingAhead(CancellationToken.None);
        connection.Gate.SetException(new IOException("reset"));
        receiving.StopReadingAhead();

        IOException failure = await Assert.ThrowsExactlyAsync<IOException>(() => ReadAsync(receiving, 16));

        Assert.AreEqual("reset", failure.Message);
    }

    [TestMethod]
    public async Task ReadAsync_CancelledToken_Throws()
    {
        var receiving = new WsReadAheadConnection(new ScriptedConnection(Encoding.Latin1.GetBytes("xy")));

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(async () => await receiving.ReadAsync(new byte[4], new CancellationToken(canceled: true)));
    }

    [TestMethod]
    public async Task WriteAsyncAndFlushAsync_GoStraightToTheConnection()
    {
        var connection = new ScriptedConnection();
        var receiving = new WsReadAheadConnection(connection);

        await receiving.WriteAsync(Encoding.Latin1.GetBytes("up"), CancellationToken.None);
        await receiving.FlushAsync(CancellationToken.None);

        CollectionAssert.AreEqual(Encoding.Latin1.GetBytes("up"), connection.Sent);
    }

    [TestMethod]
    public async Task Properties_AreTheConnectionsAndDisposingLeavesItOpen()
    {
        var connection = new GatedConnection();
        var receiving = new WsReadAheadConnection(connection);

        await receiving.DisposeAsync();

        Assert.IsTrue(receiving.IsSecure);
        Assert.AreEqual(connection.RemoteEndPoint, receiving.RemoteEndPoint);
        Assert.IsFalse(connection.IsDisposed);
    }

    private static async Task<string> ReadAsync(IConnection connection, int bufferSize)
    {
        byte[] buffer = new byte[bufferSize];
        int read = await connection.ReadAsync(buffer, CancellationToken.None);
        return Encoding.Latin1.GetString(buffer, 0, read);
    }

    /// <summary>A secure connection whose first read waits for <see cref="Gate" />; later reads give zero.</summary>
    private sealed class GatedConnection : IConnection
    {
        public TaskCompletionSource<byte[]> Gate { get; } = new();

        public int Reads { get; private set; }

        public bool IsDisposed { get; private set; }

        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 443);

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            Reads++;
            byte[] bytes = Reads == 1 ? await Gate.Task : [];
            bytes.CopyTo(buffer);
            return bytes.Length;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
