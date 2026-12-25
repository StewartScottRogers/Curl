namespace Curl.Mcp;

/// <summary>
/// Pins that <c>--ws-repl</c> reads the <c>curl</c> tool's <c>stdin</c>, the input <c>-d @-</c> reads, not the MCP host's own
/// standard input, which is the MCP transport (BL-6735, ADR-1633). The command line has no <c>-m</c>: the limit is not
/// what these tests are about, and a real one ended them with exit 28 on a busy computer (BL-7379).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class McpCurlToolWebSocketReplTests
{
    private static readonly string[] ReplArguments = ["-sS", "--ws-repl", "ws://127.0.0.1:18765/chat"];

    [TestMethod]
    public async Task RunAsync_WsReplWithStdin_SendsEachLineAndPrintsTheEchoesAndExitsZero()
    {
        EchoWebSocketTcpDialer server = new();
        McpCurlTool tool = new(new InProcessCurlCommandRunner(server), McpConfinementRoot.NotConfigured, new McpResponseCap(256), CurlMcpHost.ExtensionOptionsFor(_ => null));

        McpCurlToolResult result = await tool.RunAsync(ReplArguments, "hello\nsecond line\n", TestContext.CancellationToken);

        Assert.AreEqual(0, result.ExitCode, result.Failure?.Text ?? result.StandardError?.Content);
        Assert.AreEqual("hello\nsecond line\n", result.StandardOutput!.Content);
        CollectionAssert.AreEqual(new[] { "hello", "second line" }, server.ReceivedTexts);
    }

    [TestMethod]
    public async Task RunAsync_WsReplWithoutStdin_EndsTheSessionAtOnceAndExitsZero()
    {
        EchoWebSocketTcpDialer server = new();
        McpCurlTool tool = new(new InProcessCurlCommandRunner(server), McpConfinementRoot.NotConfigured, new McpResponseCap(256), CurlMcpHost.ExtensionOptionsFor(_ => null));

        McpCurlToolResult result = await tool.RunAsync(ReplArguments, null, TestContext.CancellationToken);

        Assert.AreEqual(0, result.ExitCode, result.Failure?.Text ?? result.StandardError?.Content);
        Assert.IsEmpty(server.ReceivedTexts);
    }

    public TestContext TestContext { get; set; } = null!;
}
