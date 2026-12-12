using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Composition;
using Curl.Protocol.Abstractions;

namespace Curl.Api.Composition;

// CurlRequest.StandardInput and StandardError (BL-6738, ADR-1636): what a C# program feeds an extension's hooks as the transfer's
// standard input and receives as its standard error. A loopback WebSocket server stands in for the peer, nothing leaves the machine.
[TestClass]
public sealed class CurlRequestStandardStreamsTests
{
    private const string WebSocketGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

    private const string NoticeUrl = "example-extension://host/";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task SendAsync_WsReplWhoseServerEndsTheConnectionWithoutAnsweringTheClose_EndsCleanly()
    {
        await using LoopbackWebSocketServer server = new(TestContext.CancellationToken, answersClose: false);
        await using CurlClient client = CurlClient.Create();

        CurlResponse response = await client.SendAsync(WsRepl(server), TestContext.CancellationToken);
        await response.Body.CopyToAsync(Stream.Null, TestContext.CancellationToken);
        await response.Body.DisposeAsync();

        CollectionAssert.AreEqual(new[] { "close:" }, (await server.FramesAsync).ToArray());
    }

    [TestMethod]
    public async Task SendAsync_WsReplWithNoStandardInput_SendsTheCloseFrameAndEndsCleanly()
    {
        await using LoopbackWebSocketServer server = new(TestContext.CancellationToken);
        await using CurlClient client = CurlClient.Create();

        CurlResponse response = await client.SendAsync(WsRepl(server), TestContext.CancellationToken);
        await response.Body.CopyToAsync(Stream.Null, TestContext.CancellationToken);
        await response.Body.DisposeAsync();

        CollectionAssert.AreEqual(new[] { "close:" }, (await server.FramesAsync).ToArray());
    }

    [TestMethod]
    public async Task SendAsync_WsReplWithAnEmptyStandardInput_SendsTheCloseFrameAndEndsCleanly()
    {
        await using LoopbackWebSocketServer server = new(TestContext.CancellationToken);
        await using CurlClient client = CurlClient.Create();

        CurlResponse response = await client.SendAsync(WsRepl(server) with { StandardInput = new MemoryStream() }, TestContext.CancellationToken);
        await response.Body.CopyToAsync(Stream.Null, TestContext.CancellationToken);
        await response.Body.DisposeAsync();

        CollectionAssert.AreEqual(new[] { "close:" }, (await server.FramesAsync).ToArray());
    }

    [TestMethod]
    public async Task SendAsync_WsReplWithAStandardInput_SendsItsLinesThenTheCloseFrame()
    {
        await using LoopbackWebSocketServer server = new(TestContext.CancellationToken);
        await using CurlClient client = CurlClient.Create();
        using MemoryStream typed = new("hello\nworld\n"u8.ToArray());

        CurlResponse response = await client.SendAsync(WsRepl(server) with { StandardInput = typed }, TestContext.CancellationToken);
        await response.Body.CopyToAsync(Stream.Null, TestContext.CancellationToken);
        await response.Body.DisposeAsync();

        CollectionAssert.AreEqual(new[] { "text:hello", "text:world", "close:" }, (await server.FramesAsync).ToArray());
    }

    [TestMethod]
    public async Task SendAsync_AHookWritingItsStandardError_ReachesTheRequestsStandardError()
    {
        using StringWriter standardError = new();
        await using CurlClient client = ClientWith(new NoticeHook());

        CurlResponse response = await client.SendAsync(
            new CurlRequest(HttpMethod.Get, NoticeUrl) { ExtensionOptions = [new("sse", null)], StandardError = standardError }, TestContext.CancellationToken);
        await response.Body.DisposeAsync();

        Assert.AreEqual("To sign in, open https://example.test/device and enter the code ABCD-EFGH." + Environment.NewLine, standardError.ToString());
    }

    [TestMethod]
    public async Task SendAsync_AHookWritingItsStandardErrorWithNoneGiven_GetsTheEmptyDefaults()
    {
        NoticeHook hook = new();
        await using CurlClient client = ClientWith(hook);

        CurlResponse response = await client.SendAsync(new CurlRequest(HttpMethod.Get, NoticeUrl) { ExtensionOptions = [new("sse", null)] }, TestContext.CancellationToken);
        await response.Body.DisposeAsync();

        Assert.AreSame(TextWriter.Null, hook.Seen!.StandardError);
        Assert.AreSame(Stream.Null, hook.Seen.StandardInput);
    }

    [TestMethod]
    public void StandardInputAndStandardError_AreNullByDefault()
    {
        CurlRequest request = new(HttpMethod.Get, "http://127.0.0.1/");

        Assert.IsNull(request.StandardInput);
        Assert.IsNull(request.StandardError);
    }

    private static CurlClient ClientWith(NoticeHook hook) =>
        CurlClient.Create(
            new CurlClientOptions(),
            _ => null,
            _ => [new ReachedExtensionHandler()],
            new ExtensionHookActivation([values => values.IsGiven(NoticeHook.Option) ? hook : null], [], [], []));

    private static CurlRequest WsRepl(LoopbackWebSocketServer server) =>
        new(HttpMethod.Get, $"ws://127.0.0.1:{server.Port}/chat") { ExtensionOptions = [new("ws-repl", null)] };

    private sealed class NoticeHook : ITransferHook
    {
        public static ExtensionOption Option { get; } = new("sse", ExtensionOptionArgument.None, "test");

        public TransferHookServices? Seen { get; private set; }

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context, Func<ITransferContext, ValueTask<TransferResult>> next) => next(context);

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context, TransferHookServices services, Func<ITransferContext, ValueTask<TransferResult>> next)
        {
            Seen = services;
            await services.StandardError.WriteLineAsync("To sign in, open https://example.test/device and enter the code ABCD-EFGH.");
            return await next(context);
        }
    }

    private sealed class ReachedExtensionHandler : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["example-extension"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => ValueTask.FromResult(TransferResult.Success(0));
    }

    /// <summary>Accepts one connection on the loopback address, performs the server side of RFC 6455's opening handshake, records each frame the client sends and answers the client's close.</summary>
    private sealed class LoopbackWebSocketServer : IAsyncDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);

        private readonly bool answersClose;

        public LoopbackWebSocketServer(CancellationToken cancellationToken, bool answersClose = true)
        {
            this.answersClose = answersClose;
            listener.Start();
            FramesAsync = Task.Run(() => ServeAsync(cancellationToken), cancellationToken);
        }

        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

        /// <summary>Gets the frames the client sent, as <c>kind:text</c>, once the client's close was answered.</summary>
        public Task<List<string>> FramesAsync { get; }

        public async ValueTask DisposeAsync()
        {
            listener.Stop();
            try
            {
                await FramesAsync;
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException or IOException)
            {
                // The test ended before the client connected.
            }
        }

        private async Task<List<string>> ServeAsync(CancellationToken cancellationToken)
        {
            using TcpClient client = await listener.AcceptTcpClientAsync(cancellationToken);
            await using NetworkStream stream = client.GetStream();
            string key = await ReadHandshakeKeyAsync(stream, cancellationToken);
            string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + WebSocketGuid)));
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"), cancellationToken);

            List<string> frames = [];
            while (true)
            {
                byte[] header = await ReadExactlyAsync(stream, 2, cancellationToken);
                byte[] mask = await ReadExactlyAsync(stream, 4, cancellationToken);
                byte[] payload = await ReadExactlyAsync(stream, header[1] & 0x7F, cancellationToken);
                for (int index = 0; index < payload.Length; index++)
                {
                    payload[index] ^= mask[index % 4];
                }

                bool isClose = (header[0] & 0x0F) == 0x8;
                frames.Add((isClose ? "close:" : "text:") + (isClose ? string.Empty : Encoding.UTF8.GetString(payload)));
                if (isClose)
                {
                    if (answersClose)
                    {
                        await stream.WriteAsync(new byte[] { 0x88, 0x02, 0x03, 0xE8 }, cancellationToken);
                    }

                    return frames;
                }
            }
        }

        private static async Task<string> ReadHandshakeKeyAsync(NetworkStream stream, CancellationToken cancellationToken)
        {
            StringBuilder request = new();
            byte[] one = new byte[1];
            while (!request.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
            {
                _ = await stream.ReadAsync(one, cancellationToken);
                request.Append((char)one[0]);
            }

            return request.ToString().Split("\r\n").Single(line => line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase)).Split(':')[1].Trim();
        }

        private static async Task<byte[]> ReadExactlyAsync(NetworkStream stream, int count, CancellationToken cancellationToken)
        {
            byte[] bytes = new byte[count];
            await stream.ReadExactlyAsync(bytes, cancellationToken);
            return bytes;
        }
    }
}
