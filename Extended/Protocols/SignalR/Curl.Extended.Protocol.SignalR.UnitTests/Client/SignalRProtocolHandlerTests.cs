using System.Net;
using System.Text;
using Curl.Extended.Protocol.SignalR.Transport;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.SignalR.Client;

/// <summary>
/// Tests the whole client flow against TransportProtocols.md ("POST [endpoint-base]/negotiate request", "WebSockets
/// (Full Duplex)") and HubProtocol.md ("Overview", "Invocation", "StreamInvocation", "StreamItem", "Completion",
/// "Close"), over scripted connections. The mask source gives zero bytes, so each client frame carries its text as is.
/// </summary>
[TestClass]
public sealed class SignalRProtocolHandlerTests
{
    private const string NegotiateBody =
        "{\"connectionToken\":\"tok\",\"connectionId\":\"cid\",\"negotiateVersion\":1,"
        + "\"availableTransports\":[{\"transport\":\"WebSockets\",\"transferFormats\":[\"Text\",\"Binary\"]}]}";

    private const string HandshakeRequest = "{\"protocol\":\"json\",\"version\":1}\u001e";

    private static readonly string Upgraded =
        "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: "
        + SignalRWebSocketUpgrade.AcceptFor(Convert.ToBase64String(new byte[16])) + "\r\n\r\n";

    [TestMethod]
    public async Task Invocation_SendsHandshakeAndInvocationWithId_WritesTheCompletionResult_HubProtocolInvocationAndCompletion()
    {
        ScriptedConnection negotiate = Negotiate();
        ScriptedConnection webSocket = Hub("{}", "{\"type\":3,\"invocationId\":\"1\",\"result\":{\"sum\":3}}");
        var connector = new ScriptedConnector(ConnectResult.Connected(negotiate), ConnectResult.Connected(webSocket));
        var output = new MemoryStream();

        TransferResult result = await Run(connector, "signalr://example.com:5000/chat?room=a", output, "{\"target\":\"Add\",\"arguments\":[1,2]}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("{\"sum\":3}\n", Encoding.UTF8.GetString(output.ToArray()));
        StringAssert.StartsWith(negotiate.WrittenText, "POST /chat/negotiate?room=a&negotiateVersion=1 HTTP/1.1\r\n");
        StringAssert.StartsWith(webSocket.WrittenText, "GET /chat?room=a&id=tok HTTP/1.1\r\n");
        StringAssert.Contains(webSocket.WrittenText, HandshakeRequest);
        StringAssert.Contains(webSocket.WrittenText, "{\"type\":1,\"invocationId\":\"1\",\"target\":\"Add\",\"arguments\":[1,2]}\u001e");
        CollectionAssert.AreEqual(new byte[] { 0x88, 0x82, 0, 0, 0, 0, 0x03, 0xE8 }, webSocket.Written[^8..]);
        Assert.IsTrue(webSocket.IsDisposed);
        Assert.AreEqual(("example.com", 5000, false), (connector.Targets[0].Host, connector.Targets[0].Port, connector.Targets[0].UseTls));
        Assert.AreEqual(("example.com", 5000, false), (connector.Targets[1].Host, connector.Targets[1].Port, connector.Targets[1].UseTls));
    }

    [TestMethod]
    public async Task WithoutData_HubCallWithInvocationId_IsAnsweredWithACompletionError_HubProtocolInvocationAndCompletion()
    {
        ScriptedConnection webSocket = Hub("{}", "{\"type\":1,\"invocationId\":\"s1\",\"target\":\"Ask\",\"arguments\":[]}", "{\"type\":7}");
        var output = new MemoryStream();

        TransferResult result = await Run(Connector(webSocket), "signalr://example.com/chat", output, null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("[\"Ask\"]\n", Encoding.UTF8.GetString(output.ToArray()));
        StringAssert.Contains(webSocket.WrittenText, "{\"type\":3,\"invocationId\":\"s1\",\"error\":\"Client didn\\u0027t provide a result.\"}\u001e");
    }

    [TestMethod]
    public async Task StreamInvocation_WritesEachStreamItemOfItsInvocation_HubProtocolStreamInvocationAndStreamItem()
    {
        ScriptedConnection webSocket = Hub(
            "{}",
            "{\"type\":6}",
            "{\"type\":2,\"invocationId\":\"1\",\"item\":1}",
            "{\"type\":2,\"invocationId\":\"9\",\"item\":\"other\"}",
            "{\"type\":3,\"invocationId\":\"9\"}",
            "{\"type\":2,\"invocationId\":\"1\",\"item\":2}",
            "{\"type\":3,\"invocationId\":\"1\"}");
        var output = new MemoryStream();

        TransferResult result = await Run(Connector(webSocket), "signalr://example.com/count", output, "{\"type\":4,\"target\":\"Counter\",\"arguments\":[2]}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("1\n2\n", Encoding.UTF8.GetString(output.ToArray()));
        StringAssert.Contains(webSocket.WrittenText, "{\"type\":4,\"invocationId\":\"1\",\"target\":\"Counter\",\"arguments\":[2]}\u001e");
    }

    [TestMethod]
    public async Task Invocation_CompletionWithoutResult_WritesNothing_HubProtocolCompletion()
    {
        var output = new MemoryStream();

        TransferResult result = await Run(Connector(Hub("{}", "{\"type\":3,\"invocationId\":\"1\"}")), "signalr://example.com/hub", output, "{\"target\":\"Go\"}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task WithoutData_WritesEachHubInvocationAsAnArray_UntilClose_HubProtocolInvocationAndClose()
    {
        ScriptedConnection webSocket = Hub(
            "{}",
            "{\"type\":1,\"target\":\"Send\",\"arguments\":[\"a\",1]}",
            "{\"type\":99}",
            "{\"type\":7}",
            "{\"type\":1,\"target\":\"Late\",\"arguments\":[]}");
        var output = new MemoryStream();

        TransferResult result = await Run(Connector(webSocket), "signalr://example.com/hub", output, null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("[\"Send\",\"a\",1]\n", Encoding.UTF8.GetString(output.ToArray()));
        Assert.IsFalse(webSocket.WrittenText.Contains("\"type\":1", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task WithoutData_WebSocketCloses_EndsWithSuccess_TransportProtocolsWebSockets()
    {
        ScriptedConnection webSocket = new([.. Encoding.Latin1.GetBytes(Upgraded), .. Frame(0x81, "{}\u001e"), .. Frame(0x88, "\u0003è")]);

        TransferResult result = await Run(Connector(webSocket), "signalr://example.com/hub", new MemoryStream(), null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    [DataRow("{\"error\":\"Unsupported protocol\"}", "SignalR hub refused the handshake: Unsupported protocol")]
    [DataRow("{\"type\":3,\"invocationId\":\"1\",\"error\":\"boom\"}", "SignalR hub method failed: boom")]
    [DataRow("{\"type\":7,\"error\":\"bye\"}", "SignalR hub closed the connection: bye")]
    [DataRow("{\"type\":7,\"error\":\"b\\u001b\\nye\"}", "SignalR hub closed the connection: b\\x1B\\x0Aye")]
    public async Task HubErrors_FailWithExit22_HubProtocolOverviewCompletionAndClose(string record, string message)
    {
        string[] records = record.StartsWith("{\"error\"", StringComparison.Ordinal) ? [record] : ["{}", record];

        TransferResult result = await Run(Connector(Hub(records)), "signalr://example.com/hub", new MemoryStream(), "{\"target\":\"Go\"}");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
    }

    [TestMethod]
    public async Task WebSocketClosedBeforeHandshakeResponse_FailsWithExit8()
    {
        ScriptedConnection webSocket = new([.. Encoding.Latin1.GetBytes(Upgraded), .. Frame(0x88, "\u0003è")]);

        TransferResult result = await Run(Connector(webSocket), "signalr://example.com/hub", new MemoryStream(), null);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("SignalR: The hub closed the WebSocket before answering the handshake.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task RecordThatIsNotAHubMessage_FailsWithExit8_HubProtocolJsonEncoding()
    {
        TransferResult result = await Run(Connector(Hub("{}", "[1]")), "signalr://example.com/hub", new MemoryStream(), null);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "SignalR: ");
    }

    [TestMethod]
    public async Task NegotiateFails_FailsWithExit8_TransportProtocolsNegotiate()
    {
        ScriptedConnection negotiate = ScriptedConnection.FromText("HTTP/1.1 500 Internal Server Error\r\nContent-Length: 0\r\n\r\n");

        TransferResult result = await Run(new ScriptedConnector(ConnectResult.Connected(negotiate)), "signalr://example.com/hub", new MemoryStream(), null);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("SignalR: The negotiate request failed with HTTP status 500.", result.ErrorMessage);
        // EXT-327: --retry reads the status from the report.
        Assert.IsTrue(result.Report!.AnsweredOverHttp);
        Assert.AreEqual(500, result.Report.ResponseCode);
        Assert.HasCount(1, result.Report.ResponseHeaders);
    }

    [TestMethod]
    public async Task NegotiateRefusedWith401_FailsWithExit22()
    {
        ScriptedConnection negotiate = ScriptedConnection.FromText("HTTP/1.1 401 X\r\nContent-Length: 0\r\n\r\n");

        TransferResult result = await Run(new ScriptedConnector(ConnectResult.Connected(negotiate)), "signalr://example.com/hub", new MemoryStream(), null);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("SignalR: The negotiate request failed with HTTP status 401.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectRefused_GivesTheConnectorsResult()
    {
        TransferResult result = await Run(new ScriptedConnector(ConnectResult.Refused("Failed to connect")), "signalrs://example.com/hub", new MemoryStream(), null);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("Failed to connect", result.ErrorMessage);
        Assert.IsTrue(result.IsConnectionRefused);
    }

    [TestMethod]
    [DataRow("not json", "SignalR: -d must be a JSON object {\"type\":1|4,\"target\":\"Method\",\"arguments\":[...]}: ")]
    [DataRow("{\"type\":2,\"target\":\"X\"}", "SignalR: -d must be a JSON object {\"type\":1|4,\"target\":\"Method\",\"arguments\":[...]}: type 2 is neither 1 nor 4")]
    [DataRow("{\"arguments\":[]}", "SignalR: -d must be a JSON object {\"type\":1|4,\"target\":\"Method\",\"arguments\":[...]}: ")]
    public async Task BadData_FailsWithExit2BeforeConnecting(string data, string messageStart)
    {
        var connector = new ScriptedConnector();

        TransferResult result = await Run(connector, "signalr://example.com/hub", new MemoryStream(), data);

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, messageStart);
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_WithoutContext_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await new SignalRProtocolHandler(new ScriptedConnector(), new RepeatingRandomSource(0)).ExecuteAsync(null!));

    [TestMethod]
    [DataRow("signalr://example.com/chat", "http://example.com/chat")]
    [DataRow("signalrs://example.com/chat", "https://example.com/chat")]
    [DataRow("SIGNALRS://example.com:8443/chat?a=b", "https://example.com:8443/chat?a=b")]
    [DataRow("signalr://example.com", "http://example.com/")]
    [DataRow("signalr://example.com:0/chat", "http://example.com:0/chat")]
    public void EndpointUrlOf_MapsTheSchemeToHttpAndKeepsPortPathAndQuery(string url, string expected) =>
        Assert.AreEqual(expected, SignalRProtocolHandler.EndpointUrlOf(CurlUrl.Parse(url)).AbsoluteUri);

    [TestMethod]
    public void SupportedSchemes_AreSignalRAndSignalRs() =>
        CollectionAssert.AreEqual(new[] { "signalr", "signalrs" }, new SignalRProtocolHandler(new ScriptedConnector(), new RepeatingRandomSource(0)).SupportedSchemes.ToArray());

    [TestMethod]
    public async Task Upload_IsSentAsTheInvocationExactlyAsDataWould()
    {
        ScriptedConnection negotiate = Negotiate();
        ScriptedConnection webSocket = Hub("{}", "{\"type\":3,\"invocationId\":\"1\",\"result\":1}");
        var connector = new ScriptedConnector(ConnectResult.Connected(negotiate), ConnectResult.Connected(webSocket));

        TransferResult result = await Run(connector, "signalr://example.com/hub", new MemoryStream(), null, "{\"type\":1,\"target\":\"A\",\"arguments\":[]}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.Contains(webSocket.WrittenText, "\"target\":\"A\"");
    }

    [TestMethod]
    public async Task DataAndUpload_DataWins()
    {
        ScriptedConnection webSocket = Hub("{}", "{\"type\":3,\"invocationId\":\"1\",\"result\":1}");

        TransferResult result = await Run(Connector(webSocket), "signalr://example.com/hub", new MemoryStream(), "{\"target\":\"D\",\"arguments\":[]}", "{\"target\":\"U\",\"arguments\":[]}");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.Contains(webSocket.WrittenText, "\"target\":\"D\"");
        Assert.IsFalse(webSocket.WrittenText.Contains("\"target\":\"U\"", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task CallBodyAsync_NeitherDataNorUpload_IsNone() =>
        Assert.IsNull(await SignalRProtocolHandler.CallBodyAsync(new TransferContext { Url = CurlUrl.Parse("signalr://example.com/hub"), Output = new MemoryStream() }));

    [TestMethod]
    public async Task WithoutData_AfterAHubLine_ReportsTheBytesWrittenSoFarToTheProgress()
    {
        var progress = new RecordingProgress();
        var output = new MemoryStream();
        var handler = new SignalRProtocolHandler(Connector(Hub("{}", "{\"type\":1,\"target\":\"Send\",\"arguments\":[]}", "{\"type\":7}")), new RepeatingRandomSource(0));

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("signalr://example.com/chat"), Output = output, Progress = progress });

        Assert.IsGreaterThan(0, output.Length);
        Assert.AreEqual(output.Length, progress.Downloaded.Single());
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    private sealed class RecordingProgress : ITransferProgress
    {
        public List<long> Downloaded { get; } = [];

        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Downloaded.Add(bytesSoFar);

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }
    }

    private static ScriptedConnection Negotiate() =>
        ScriptedConnection.FromText($"HTTP/1.1 200 OK\r\nContent-Length: {NegotiateBody.Length}\r\n\r\n{NegotiateBody}");

    private static ScriptedConnection Hub(params string[] records) =>
        new([.. Encoding.Latin1.GetBytes(Upgraded), .. records.SelectMany(record => Frame(0x81, record + "\u001e"))]);

    private static ScriptedConnector Connector(ScriptedConnection webSocket) =>
        new(ConnectResult.Connected(Negotiate()), ConnectResult.Connected(webSocket));

    private static byte[] Frame(byte first, string payload)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(payload);
        return [first, (byte)bytes.Length, .. bytes];
    }

    private static ValueTask<TransferResult> Run(ScriptedConnector connector, string url, MemoryStream output, string? data, string? upload = null) =>
        new SignalRProtocolHandler(connector, new RepeatingRandomSource(0)).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            Upload = upload is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(upload)),
            PostData = data is null ? (ReadOnlyMemory<byte>?)null : new ReadOnlyMemory<byte>(Encoding.UTF8.GetBytes(data)),
        });

    [TestMethod]
    public async Task ExecuteAsync_TheConnectionIsReset_FailsWithExit56()
    {
        var connector = new ScriptedConnector(ConnectResult.Connected(new ResettingConnection()));

        TransferResult result = await Run(connector, "signalr://example.com/chat", new MemoryStream(), null);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", result.ErrorMessage);
    }

    // EXT-224 (BL-6905): a call the hub received and then failed still sent its body.
    [TestMethod]
    [DataRow("{\"type\":3,\"invocationId\":\"1\",\"error\":\"Method does not exist.\"}", 15)]
    [DataRow("{\"type\":7,\"error\":\"bye\"}", 15)]
    [DataRow("[1]", 15)]
    public async Task ExecuteAsync_HubFailsAfterTheCallWasSent_ReportsTheBodyBytesAsUploadSize(string record, long expectedUploadSize)
    {
        TransferResult result = await Run(Connector(Hub("{}", record)), "signalr://example.com/hub", new MemoryStream(), "{\"target\":\"Go\"}");

        Assert.AreNotEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(expectedUploadSize, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_HubRefusesTheHandshake_ReportsNoUploadBecauseTheCallWasNeverSent()
    {
        TransferResult result = await Run(Connector(Hub("{\"error\":\"Unsupported protocol\"}")), "signalr://example.com/hub", new MemoryStream(), "{\"target\":\"Go\"}");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_WebSocketClosesBeforeTheHandshakeAnswer_ReportsNoUpload()
    {
        ScriptedConnection webSocket = new([.. Encoding.Latin1.GetBytes(Upgraded), .. Frame(0x88, "\u0003è")]);

        TransferResult result = await Run(Connector(webSocket), "signalr://example.com/hub", new MemoryStream(), "{\"target\":\"Go\"}");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheConnectionIsResetBeforeAnythingIsSent_ReportsNoUpload()
    {
        TransferResult result = await Run(new ScriptedConnector(ConnectResult.Connected(new ResettingConnection())), "signalr://example.com/chat", new MemoryStream(), "{\"target\":\"Go\"}");

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
    }

    private sealed class ResettingConnection : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            throw new IOException("An existing connection was forcibly closed by the remote host.");

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [TestMethod]
    [DataRow(null, 1L, CurlExitCode.FilesizeExceeded)]
    [DataRow(5L, null, CurlExitCode.NotBuiltIn)]
    public async Task ExecuteAsync_ResumeOrMaxFileSize_IsNotIgnored_Ext246(long? resumeFrom, long? maxFileSize, CurlExitCode expected)
    {
        var connector = new ScriptedConnector(ConnectResult.Connected(Negotiate()), ConnectResult.Connected(Hub("{}", "{\"type\":3,\"invocationId\":\"1\",\"result\":3}")));
        MemoryStream output = new();
        TransferContext context = new() { Url = CurlUrl.Parse("signalr://example.com/chat"), Output = output, ResumeFrom = resumeFrom, MaxFileSize = maxFileSize, PostData = "{\"target\":\"Add\",\"arguments\":[]}"u8.ToArray() };

        TransferResult result = await new SignalRProtocolHandler(connector, new RepeatingRandomSource(0)).ExecuteAsync(context);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(0, output.Length);
    }
}
