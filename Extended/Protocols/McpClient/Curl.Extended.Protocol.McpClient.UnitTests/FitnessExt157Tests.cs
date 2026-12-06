using System.Text;
using Curl.Extended.Protocol.McpClient.Client;
using Curl.Extended.Protocol.McpClient.StreamableHttp;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.McpClient;

/// <summary>
/// EXT-157: a <c>tools/list</c> whose server gives a <c>nextCursor</c> it already gave never ends, since "Utilities &gt;
/// Pagination" says a cursor is an opaque position and the same position yields the same page. It ends with exit 8 instead.
/// </summary>
[TestClass]
public sealed class FitnessExt157Tests
{
    private const string InitializeResult = """{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-06-18","capabilities":{"tools":{}},"serverInfo":{"name":"s","version":"1"}}}""";
    private const string Accepted = "HTTP/1.1 202 Accepted\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    public async Task ExecuteAsync_ServerRepeatsTheSameNextCursor_EndsWithExit8NamingTheCursorAndCountsTheBytesWritten()
    {
        var connection = new RecordedConnection(
            JsonReply(InitializeResult) + Accepted
            + JsonReply(ListReply(2, "t", "same"))
            + JsonReply(ListReply(3, "t", "same")));
        var output = new MemoryStream();

        var result = await ExecuteAsync(connection, output);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "\"same\"");
        Assert.AreEqual("t\td\nt\td\n", Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual(output.Length, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_CursorsCycleBackToAnEarlierOne_EndsWithExit8NamingTheCursor()
    {
        var connection = new RecordedConnection(
            JsonReply(InitializeResult) + Accepted
            + JsonReply(ListReply(2, "a", "p1"))
            + JsonReply(ListReply(3, "b", "p2"))
            + JsonReply(ListReply(4, "c", "p1")));

        var result = await ExecuteAsync(connection, new MemoryStream());

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "\"p1\"");
    }

    private static string ListReply(int id, string name, string nextCursor) =>
        $$$"""{"jsonrpc":"2.0","id":{{{id}}},"result":{"tools":[{"name":"{{{name}}}","description":"d","inputSchema":{}}],"nextCursor":"{{{nextCursor}}}"}}""";

    private static async Task<TransferResult> ExecuteAsync(RecordedConnection connection, Stream output)
    {
        var handler = new McpProtocolHandler(new ScriptedMcpConnector(ConnectResult.Connected(connection)), new ScriptedMcpServerProcessStarter(null));
        return await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("mcp://example.com/mcp"), Output = output });
    }

    private static string JsonReply(string json) =>
        $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {Encoding.UTF8.GetByteCount(json)}\r\n\r\n{json}";
}
