using System.Net;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

[TestClass]
public sealed class ImapCancelledGreetingWaitTests
{
    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileAwaitingTheGreeting_CarriesTheClosingLine()
    {
        // curl 8.24.0 -m 2 imap://h/ against a server silent after its greeting: "* Operation timed out after ...",
        // then "* closing connection #0" (STD-578).
        QueuedConnector connector = new(ConnectResult.Connected(new CancellingConnection(), null, connectionNumber: 2));
        TransferContext context = new() { Url = CurlUrl.Parse("imap://h/"), Output = new MemoryStream() };

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await new ImapProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(context));

        Assert.AreEqual("closing connection #2", cancelled.Data["Curl.Engine.ClosingConnectionLine"]);
    }

    private sealed class CancellingConnection : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => throw new OperationCanceledException();

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
