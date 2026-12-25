using System.Text;
using Curl.Extended.Protocol.McpClient.Client;
using Curl.Extended.Protocol.McpClient.Stdio;
using Curl.Extended.Protocol.McpClient.StreamableHttp;
using Curl.Extended.Protocol.McpClient.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.McpClient;

/// <summary>
/// EXT-298: a server's <c>ping</c> is answered with an empty result (MCP 2025-06-18, "Utilities &gt; Ping").
/// EXT-299: a tool result with no content items prints its <c>structuredContent</c> ("Server Features &gt; Tools").
/// </summary>
[TestClass]
public sealed class FitnessExt298And299Tests
{
    private const string Ping = """{"jsonrpc":"2.0","id":"s1","method":"ping"}""";
    private const string PingAnswer = """{"jsonrpc":"2.0","id":"s1","result":{}}""";
    private const string Result = """{"jsonrpc":"2.0","id":1,"result":{"tools":[]}}""";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task SendRequestAsync_OverStdioWithAPingBeforeTheResponse_AnswersThePingAndReturnsTheResponse()
    {
        var process = new InMemoryMcpServerProcess(Ping + "\n" + Result + "\n");
        await using var session = new McpStdioSession(process, TimeProvider.System);
        var request = new McpRequestWriter().WriteListTools(cursor: null);

        var response = await session.SendRequestAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(1L, response.Id);
        Assert.AreEqual(Encoding.UTF8.GetString(request.Bytes) + "\n" + PingAnswer + "\n", process.WrittenInput);
    }

    [TestMethod]
    [DataRow("""{"jsonrpc":"2.0","id":7,"method":"ping"}""", """{"jsonrpc":"2.0","id":7,"result":{}}""", DisplayName = "number id")]
    [DataRow("""{"jsonrpc":"2.0","id":"s1","method":"ping","params":{}}""", PingAnswer, DisplayName = "with params")]
    [DataRow("""{"jsonrpc":"2.0","method":"ping"}""", null, DisplayName = "no id, so a notification")]
    [DataRow("""{"jsonrpc":"2.0","id":null,"method":"ping"}""", null, DisplayName = "null id")]
    [DataRow("""{"jsonrpc":"2.0","id":7,"method":"roots/list"}""", null, DisplayName = "another request")]
    [DataRow("""{"jsonrpc":"2.0","id":7,"method":8}""", null, DisplayName = "method is not a string")]
    [DataRow("""{"jsonrpc":"2.0","id":7,"result":{}}""", null, DisplayName = "a response")]
    public void WritePingAnswer_AnswersOnlyAPingRequest(string message, string? answer)
    {
        var written = McpResponseReader.WritePingAnswer(Encoding.UTF8.GetBytes(message));

        Assert.AreEqual(answer, written is null ? null : Encoding.UTF8.GetString(written));
    }

    [TestMethod]
    public async Task SendRequestAsync_OverHttpWithAPingInTheEventStream_PostsTheAnswerOnASecondConnectionAndReadsOn()
    {
        var stream = new RecordedConnection(
            "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nMcp-Session-Id: abc\r\n\r\n"
            + $"data: {Ping}\n\ndata: {Result}\n\n");
        var answers = new RecordedConnection("HTTP/1.1 202 Accepted\r\nContent-Length: 0\r\n\r\n");
        Queue<RecordedConnection> connections = new([stream, answers]);
        await using var transport = new McpStreamableHttpTransport(_ => ValueTask.FromResult<IConnection>(connections.Dequeue()), "example.com", "/mcp");

        var response = await transport.SendRequestAsync(new McpRequestWriter().WriteListTools(cursor: null), TestContext.CancellationToken);

        Assert.AreEqual("""{"tools":[]}""", response.Result!.Value.GetRawText());
        StringAssert.Contains(answers.Written, "Mcp-Session-Id: abc\r\n\r\n" + PingAnswer);
        Assert.IsTrue(answers.IsDisposed);
        Assert.IsTrue(stream.IsDisposed);
    }

    [TestMethod]
    public async Task SendRequestAsync_OverHttpWhenThePingAnswerIsRefused_FailsAndClosesBothConnections()
    {
        var stream = new RecordedConnection($"HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\n\r\ndata: {Ping}\n\ndata: {Result}\n\n");
        var answers = new RecordedConnection("HTTP/1.1 500 Oops\r\nContent-Length: 0\r\n\r\n");
        Queue<RecordedConnection> connections = new([stream, answers]);
        await using var transport = new McpStreamableHttpTransport(_ => ValueTask.FromResult<IConnection>(connections.Dequeue()), "example.com", "/mcp");

        var exception = await Assert.ThrowsExactlyAsync<McpHttpException>(
            () => transport.SendRequestAsync(new McpRequestWriter().WriteListTools(cursor: null), TestContext.CancellationToken));

        Assert.AreEqual(500, exception.StatusCode);
        Assert.IsTrue(answers.IsDisposed);
        Assert.IsTrue(stream.IsDisposed);
    }

    [TestMethod]
    [DataRow("""{"content":[],"structuredContent":{"v":1},"isError":false}""", "{\"v\":1}\n", DisplayName = "structured only")]
    [DataRow("""{"content":[{"type":"text","text":"one"}],"structuredContent":{"v":1}}""", "one\n", DisplayName = "content wins")]
    [DataRow("""{"content":[]}""", "", DisplayName = "neither")]
    public async Task ExecuteAsync_ToolCall_PrintsStructuredContentOnlyWhenThereIsNoContent(string toolResult, string expected)
    {
        var process = new InMemoryMcpServerProcess(
            """{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-06-18","capabilities":{"tools":{}}}}""" + "\n"
            + """{"jsonrpc":"2.0","id":2,"result":""" + toolResult + "}\n");
        var output = new MemoryStream();
        var handler = new McpProtocolHandler(new ScriptedMcpConnector(ConnectResult.Connected(new RecordedConnection(string.Empty))), new ScriptedMcpServerProcessStarter(process));

        var result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("mcp+stdio://localhost/server"),
            Output = output,
            PostData = """{"name":"t"}"""u8.ToArray(),
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(expected, Encoding.UTF8.GetString(output.ToArray()));
    }

    [TestMethod]
    public void ReadCallToolResult_StructuredContentThatIsNotAnObject_Throws()
    {
        using var document = System.Text.Json.JsonDocument.Parse("""{"content":[],"structuredContent":1}""");

        Assert.ThrowsExactly<McpWireFormatException>(() => McpResponseReader.ReadCallToolResult(document.RootElement));
    }
}
