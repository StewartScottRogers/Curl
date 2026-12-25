using System.Net;
using Curl.Original.Protocol.Gopher.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Gopher;

[TestClass]
public sealed class GopherCancelledReplyWaitTests
{
    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileAwaitingTheReply_CarriesTheClosingLineAndRequestSize()
    {
        // curl 8.24.0 -m 2 gopher://h/1x against a silent server: "* Operation timed out after ...",
        // "* closing connection #0", and %{size_request} 3 (STD-578).
        FakeConnector connector = new(ConnectResult.Connected(new CancellingConnection(), null, connectionNumber: 2));
        TransferContext context = new() { Url = CurlUrl.Parse("gopher://h/1x"), Output = new MemoryStream() };

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await new GopherProtocolHandler(connector).ExecuteAsync(context));

        Assert.AreEqual("closing connection #2", cancelled.Data["Curl.Engine.ClosingConnectionLine"]);
        Assert.AreEqual(3L, ((TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!).RequestSize);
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
