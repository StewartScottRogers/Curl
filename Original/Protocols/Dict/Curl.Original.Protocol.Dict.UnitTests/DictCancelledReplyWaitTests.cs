using System.Net;
using Curl.Original.Protocol.Dict.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Dict;

[TestClass]
public sealed class DictCancelledReplyWaitTests
{
    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileAwaitingTheReply_CarriesTheClosingLineAndRequestSize()
    {
        // curl 8.24.0 -m 2 dict://h/d:x against a silent server: "* Operation timed out after ...",
        // "* closing connection #0", and %{size_request} 41 (STD-578).
        RecordingConnector connector = new(ConnectResult.Connected(new CancellingConnection(), null, connectionNumber: 2));
        TransferContext context = new() { Url = CurlUrl.Parse("dict://h/d:x"), Output = new MemoryStream() };

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await new DictProtocolHandler(connector).ExecuteAsync(context));

        Assert.AreEqual("closing connection #2", cancelled.Data["Curl.Engine.ClosingConnectionLine"]);
        Assert.AreEqual(41L, ((TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!).RequestSize);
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
