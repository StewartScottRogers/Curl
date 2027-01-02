using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.WebSocketRepl.Session;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WebSocketRepl.Transfer;

/// <summary>Pins how <c>--ws-repl</c> takes over a <c>ws://</c> or <c>wss://</c> transfer (ADR-1081, RFC 6455).</summary>
[TestClass]
public sealed class WebSocketReplTransferHookTests
{
    private static readonly byte[] RfcResponse = Encoding.ASCII.GetBytes(
        "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
        + "Sec-WebSocket-Accept: s3pPLMBiTxaQ9kYGzzhZRbK+xOo=\r\n\r\n");

    public TestContext TestContext { get; set; } = null!;

    // RFC 6455 section 4.1: the request goes to the URL's resource, with the port in Host when it is not the default;
    // sections 5.6 and 5.5.1: a text message is shown, and the server's close is answered and ends the session.
    [TestMethod]
    public async Task ExecuteAsync_WsUrl_HandshakesShowsMessagesAndSucceedsOnTheServersClose()
    {
        ScriptedConnection connection = new((1, [.. RfcResponse, 0x81, 0x02, (byte)'h', (byte)'i', 0x88, 0x02, 0x03, 0xE8]));
        RecordingConnector connector = new(ConnectResult.Connected(connection));
        TransferContext context = Context("ws://server.example.com:8080/chat?room=1");

        TransferResult result = await Hook(new ScriptedLineReader(false)).ExecuteAsync(context, Services(connector), NeverSent);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hi\n", Encoding.UTF8.GetString(((MemoryStream)context.Output).ToArray()));
        ConnectTarget target = connector.Targets.Single();
        Assert.AreEqual(("server.example.com", 8080, false), (target.Host, target.Port, target.UseTls));
        StringAssert.StartsWith(
            Encoding.ASCII.GetString(connection.Writes[0]), "GET /chat?room=1 HTTP/1.1\r\nHost: server.example.com:8080\r\n");
    }

    // RFC 6455 section 3: wss uses TLS, on port 443 by default; the Host header then carries no port.
    [TestMethod]
    public async Task ExecuteAsync_WssUrlOnTheDefaultPort_ConnectsWithTlsAndSucceedsWhenTheConnectionEnds()
    {
        ScriptedConnection connection = new((1, RfcResponse));
        RecordingConnector connector = new(ConnectResult.Connected(connection));

        TransferResult result = await Hook(new ScriptedLineReader(false))
            .ExecuteAsync(Context("WSS://server.example.com"), Services(connector), NeverSent);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        ConnectTarget target = connector.Targets.Single();
        Assert.AreEqual(("server.example.com", 443, true), (target.Host, target.Port, target.UseTls));
        StringAssert.StartsWith(Encoding.ASCII.GetString(connection.Writes[0]), "GET / HTTP/1.1\r\nHost: server.example.com\r\n");
    }

    // RFC 6455 section 4.1: a response other than 101 fails the WebSocket connection.
    [TestMethod]
    public async Task ExecuteAsync_HandshakeRefused_FailsAsAWeirdServerReply()
    {
        ScriptedConnection connection = new((1, "HTTP/1.1 400 Bad Request\r\n\r\n"u8.ToArray()));

        TransferResult result = await Hook(new ScriptedLineReader(true))
            .ExecuteAsync(Context("ws://server.example.com/chat"), Services(new RecordingConnector(ConnectResult.Connected(connection))), NeverSent);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "Refused WebSocket upgrade: ");
    }

    // RFC 6455 section 5.1: a client fails the connection on a masked frame from the server.
    [TestMethod]
    public async Task ExecuteAsync_ServerSendsAMaskedFrame_FailsAsARecvError()
    {
        ScriptedConnection connection = new((1, [.. RfcResponse, 0x81, 0x81, 0, 0, 0, 0, (byte)'x']));

        TransferResult result = await Hook(new ScriptedLineReader(false))
            .ExecuteAsync(Context("ws://server.example.com/chat"), Services(new RecordingConnector(ConnectResult.Connected(connection))), NeverSent);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("WebSocket protocol violation: [WS] masked input frame", result.ErrorMessage);
    }

    // The first session's read is still pending when the server closes it; the line it gets goes to the next URL.
    [TestMethod]
    public async Task ExecuteAsync_ServerClosesWhileALineIsAwaited_TheNextSessionSendsThatLine()
    {
        ScriptedConnection first = new((1, [.. RfcResponse, 0x88, 0x02, 0x03, 0xE8]));
        ScriptedConnection second = new((1, RfcResponse), (2, [0x88, 0x02, 0x03, 0xE8]));
        PendingLineReader reader = new();
        WebSocketReplTransferHook hook = Hook(reader);

        await hook.ExecuteAsync(
            Context("ws://server.example.com/one"), Services(new RecordingConnector(ConnectResult.Connected(first))), NeverSent);
        await reader.FirstReadStarted.WaitAsync(TestContext.CancellationToken);
        Task<TransferResult> secondTransfer = hook.ExecuteAsync(
            Context("ws://server.example.com/two"), Services(new RecordingConnector(ConnectResult.Connected(second))), NeverSent).AsTask();
        reader.TypeFirstLine("hi");
        TransferResult result = await secondTransfer.WaitAsync(TestContext.CancellationToken);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(2, first.Writes);
        // A masked text frame; the fixed random source's mask is the sample nonce's first four bytes, "the ".
        CollectionAssert.AreEqual(
            new byte[] { 0x81, 0x82, (byte)'t', (byte)'h', (byte)'e', (byte)' ', (byte)('h' ^ 't'), (byte)('i' ^ 'h') }, second.Writes[1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectFails_FailsWithTheConnectorsExitCode()
    {
        RecordingConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        TransferResult result = await Hook(new ScriptedLineReader(true))
            .ExecuteAsync(Context("ws://server.example.com/chat"), Services(connector), NeverSent);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("refused", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectFailureQuotingControlCharacters_EscapesThem()
    {
        RecordingConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "closed (\u001b\nred)"));

        TransferResult result = await Hook(new ScriptedLineReader(true))
            .ExecuteAsync(Context("ws://server.example.com/chat"), Services(connector), NeverSent);

        Assert.AreEqual("closed (\\x1B\\x0Ared)", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_HttpUrl_LeavesTheTransferToCurl()
    {
        RecordingConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "unused"));
        TransferContext context = Context("http://server.example.com/");
        ITransferContext? sent = null;

        TransferResult result = await Hook(new ScriptedLineReader(true)).ExecuteAsync(context, Services(connector), given =>
        {
            sent = given;
            return ValueTask.FromResult(TransferResult.Success(7));
        });

        Assert.AreSame(context, sent);
        Assert.AreEqual(7, result.BytesTransferred);
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutServices_FailsAsAFailedInit()
    {
        TransferResult result = await Hook(new ScriptedLineReader(true)).ExecuteAsync(Context("ws://server.example.com/"), NeverSent);

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.AreEqual(WebSocketReplTransferHook.NoServicesMessage, result.ErrorMessage);
    }

    // BL-6735: the lines come from the transfer's own standard input (curl-mcp's tool stdin), not from the process's; the end of
    // that input sends the close (RFC 6455 section 5.5.1) and the server's answer ends the session.
    [TestMethod]
    public async Task ExecuteAsync_TheServicesStandardInput_SendsItsLinesAndClosesAtItsEnd()
    {
        ScriptedConnection connection = new(
            (1, RfcResponse), (2, [0x81, 0x05, (byte)'h', (byte)'e', (byte)'l', (byte)'l', (byte)'o']), (3, [0x88, 0x02, 0x03, 0xE8]));
        TransferContext context = Context("ws://server.example.com/chat");
        WebSocketReplTransferHook hook = new(WebSocketReplExtension.LinesOver, new FixedRandomSource(Encoding.ASCII.GetBytes("the sample nonce")));
        using MemoryStream standardInput = new("hello\n"u8.ToArray());

        TransferResult result = await hook.ExecuteAsync(
            context, new TransferHookServices(new RecordingConnector(ConnectResult.Connected(connection)), new UnusedListener()) { StandardInput = standardInput }, NeverSent);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hello\n", Encoding.UTF8.GetString(((MemoryStream)context.Output).ToArray()));
        Assert.HasCount(3, connection.Writes);
        // A masked text frame; the fixed random source's mask is the sample nonce's first four bytes, "the ".
        CollectionAssert.AreEqual(
            new byte[] { 0x81, 0x85, (byte)'t', (byte)'h', (byte)'e', (byte)' ', (byte)('h' ^ 't'), (byte)('e' ^ 'h'), (byte)('l' ^ 'e'), (byte)('l' ^ ' '), (byte)('o' ^ 't') },
            connection.Writes[1]);
        Assert.AreEqual(0x88, connection.Writes[2][0]);
    }

    // ADR-2064 (BL-7737): the session is the transfer, so it goes over the transfer's connector (--npipe, --vm-socket).
    [TestMethod]
    public async Task ExecuteAsync_WithATransferConnector_ConnectsThroughIt()
    {
        TransferHookServices services = new(new RecordingConnector(ConnectResult.Failed(CurlExitCode.CouldntConnect, "by address")), new UnusedListener())
        {
            TransferConnector = new RecordingConnector(ConnectResult.Failed(CurlExitCode.CouldntConnect, "no pipe")),
        };

        TransferResult result = await Hook(new ScriptedLineReader(true)).ExecuteAsync(Context("ws://server.example.com/chat"), services, NeverSent);

        Assert.AreEqual("no pipe", result.ErrorMessage);
    }

    private static WebSocketReplTransferHook Hook(TextReader input) =>
        new(OneReader(input), new FixedRandomSource(Encoding.ASCII.GetBytes("the sample nonce")));

    private static Func<Stream, WebSocketReplLineReader> OneReader(TextReader input)
    {
        WebSocketReplLineReader lines = new(input);
        return _ => lines;
    }

    private static TransferHookServices Services(IConnector connector) => new(connector, new UnusedListener());

    private static ValueTask<TransferResult> NeverSent(ITransferContext context) => throw new AssertFailedException("curl's handler ran.");

    private TransferContext Context(string url) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = new MemoryStream(),
        CancellationToken = TestContext.CancellationToken,
    };

    [TestMethod]
    public async Task ExecuteAsync_RefusingStatusLineHoldingControlCharacters_IsQuotedEscaped()
    {
        ScriptedConnection connection = new((1, "HTTP/1.1 400 \u001b[2J\nx\r\n\r\n"u8.ToArray()));

        TransferResult result = await Hook(new ScriptedLineReader(true))
            .ExecuteAsync(Context("ws://server.example.com/chat"), Services(new RecordingConnector(ConnectResult.Connected(connection))), NeverSent);

        Assert.AreEqual("Refused WebSocket upgrade: the server answered \"HTTP/1.1 400 \\x1B[2J\\x0Ax\", not 101 Switching Protocols", result.ErrorMessage);
    }
}
