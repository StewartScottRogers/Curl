using System.Net;
using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.WebSocketRepl.Session;
using Curl.Extension.WebSocketRepl.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WebSocketRepl;

/// <summary>EXT-188: a <c>--ws-repl</c> connection the server resets is a receive failure (exit 56), not an unmapped exit 2.</summary>
[TestClass]
public sealed class FitnessExt188Tests
{
    private const string ResetMessage = "Unable to read data from the transport connection: An existing connection was forcibly closed by the remote host.";

    private static readonly byte[] HandshakeThenHello =
    [
        .. Encoding.ASCII.GetBytes(
            "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
            + "Sec-WebSocket-Accept: s3pPLMBiTxaQ9kYGzzhZRbK+xOo=\r\n\r\n"),
        0x81, 0x05, .. "hello"u8,
    ];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ExecuteAsync_ServerResetsTheConnection_FailsAsARecvErrorAfterShowingWhatArrived()
    {
        ResettingConnection connection = new(HandshakeThenHello);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:48200/rst"),
            Output = new MemoryStream(),
            CancellationToken = TestContext.CancellationToken,
        };
        WebSocketReplTransferHook hook = new(_ => new WebSocketReplLineReader(new StringReader(string.Empty)), new FixedRandomSource(Encoding.ASCII.GetBytes("the sample nonce")));

        TransferResult result = await hook.ExecuteAsync(
            context, new TransferHookServices(new RecordingConnector(ConnectResult.Connected(connection)), new UnusedListener()),
            _ => throw new AssertFailedException("curl's handler ran."));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(ResetMessage, result.ErrorMessage);
        Assert.AreEqual("hello\n", Encoding.UTF8.GetString(((MemoryStream)context.Output).ToArray()));
    }

    /// <summary>Reads the given bytes once, then fails the next read as a reset does.</summary>
    private sealed class ResettingConnection(byte[] bytes) : IConnection
    {
        private bool isServed;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (isServed)
            {
                throw new IOException(ResetMessage);
            }

            isServed = true;
            bytes.CopyTo(buffer);
            return ValueTask.FromResult(bytes.Length);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
