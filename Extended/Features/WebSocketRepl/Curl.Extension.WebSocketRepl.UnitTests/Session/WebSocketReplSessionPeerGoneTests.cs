using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WebSocketRepl.Session;

/// <summary>BL-6738: the end of input sends the close, and a peer that has already gone ends the session, it does not fail it.</summary>
[TestClass]
public sealed class WebSocketReplSessionPeerGoneTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task RunAsync_EndOfInputAndAPeerThatEndedTheConnection_EndsWithTheConnectionEndedNotWithTheFailedSend()
    {
        PeerGoneConnection connection = new();
        using WebSocketReplSession session = new(connection, new FixedRandomSource());
        using WebSocketReplLineReader lines = new(new StringReader(string.Empty));

        WebSocketReplOutcome outcome = await session.RunAsync(lines, Stream.Null, ReadOnlyMemory<byte>.Empty, TestContext.CancellationToken);

        Assert.AreEqual(new WebSocketReplOutcome(WebSocketReplEnding.ConnectionEnded, null), outcome);
        Assert.AreEqual(1, connection.SendsAttempted);
    }

    /// <summary>Fails every write as a closed peer does, and ends the connection (reads zero) once a write has been attempted.</summary>
    private sealed class PeerGoneConnection : IConnection
    {
        private readonly TaskCompletionSource sendAttempted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int SendsAttempted { get; private set; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            await sendAttempted.Task.WaitAsync(cancellationToken);
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            SendsAttempted++;
            sendAttempted.SetResult();
            throw new IOException("Unable to write data to the transport connection: Broken pipe.");
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
