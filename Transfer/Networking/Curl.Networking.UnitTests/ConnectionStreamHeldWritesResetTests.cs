using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A reset that follows a server's answer at once discards what no waiting read has taken, so
/// <see cref="ConnectionStream" /> posts its read before it sends the writes it held back: under TLS 1.2 the server's
/// <c>Finished</c> then arrives, the handshake succeeds and the request is what fails, as with curl (BL-7425).
/// </summary>
[TestClass]
public sealed class ConnectionStreamHeldWritesResetTests
{
    [TestMethod]
    public async Task ReadAsync_AServerThatResetsAsSoonAsItAnswersTheHeldWrites_GivesTheAnswerAndFailsTheNextWrite()
    {
        var connection = new ResetsOnceAnsweredConnection();
        await using var stream = new ConnectionStream(connection) { HoldsWritesAfterFirstRead = true };
        Assert.AreEqual(1, await stream.ReadAsync(new byte[1]));
        await stream.WriteAsync("flight"u8.ToArray());

        // SslStream asks with an empty buffer first, then with room for the answer.
        var empty = await stream.ReadAsync(Memory<byte>.Empty);
        var answer = new byte[16];
        var count = await stream.ReadAsync(answer);

        Assert.AreEqual(0, empty);
        CollectionAssert.AreEqual("answer"u8.ToArray(), answer[..count]);
        await stream.ReleaseHeldWritesAsync(CancellationToken.None);
        await Assert.ThrowsAsync<IOException>(async () => await stream.WriteAsync("request"u8.ToArray()));
    }

    [TestMethod]
    public async Task ReadAsync_AServerThatResetsAsSoonAsItAnswersTheFlushedFlight_GivesTheAnswerAndFailsTheNextWrite()
    {
        var connection = new ResetsOnceAnsweredConnection();
        await using var stream = new ConnectionStream(connection) { HoldsWritesUntilFlushed = true, PostsReadBeforeFlush = true };
        Assert.AreEqual(1, await stream.ReadAsync(new byte[1]));
        await stream.WriteAsync("flight"u8.ToArray());
        await stream.FlushAsync();

        var answer = new byte[16];
        var count = await stream.ReadAsync(answer);

        CollectionAssert.AreEqual("answer"u8.ToArray(), answer[..count]);
        stream.PostsReadBeforeFlush = false;
        await stream.WriteAsync("request"u8.ToArray());
        await Assert.ThrowsAsync<IOException>(async () => await stream.FlushAsync());
    }

    // Gives one byte to the first read. Its first write is answered, and the connection reset at once: a read waiting then
    // takes the answer, and without one the answer is lost. Every later read and write fails.
    private sealed class ResetsOnceAnsweredConnection : IConnection
    {
        private TaskCompletionSource<byte[]>? _waiting;

        private bool _greeted;

        private bool _reset;

        public bool IsSecure => false;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!_greeted)
            {
                _greeted = true;
                return 1;
            }

            if (_reset)
            {
                throw ResetFailure();
            }

            _waiting = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            var bytes = await _waiting.Task;
            bytes.CopyTo(buffer);
            return bytes.Length;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (_reset)
            {
                return ValueTask.FromException(ResetFailure());
            }

            _reset = true;
            _waiting?.SetResult("answer"u8.ToArray());
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private static IOException ResetFailure() => new("The connection was reset.", new SocketException((int)SocketError.ConnectionReset));
    }
}
