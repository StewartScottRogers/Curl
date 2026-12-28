using Curl.Extended.Protocol.McpClient.Client;
using Curl.Extended.Protocol.McpClient.StreamableHttp;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.McpClient;

/// <summary>EXT-327: a refused HTTP status is reported as one, so <c>--retry</c> sees a 503 and its <c>Retry-After</c>.</summary>
[TestClass]
public sealed class FitnessExt327Tests
{
    [TestMethod]
    public async Task ExecuteAsync_ServerAnswers503_ReportsTheStatusAndItsHeaders()
    {
        var connection = new RecordedConnection("HTTP/1.1 503 Service Unavailable\r\nRetry-After: 1\r\nContent-Length: 0\r\n\r\n");
        var handler = new McpProtocolHandler(new ScriptedMcpConnector(ConnectResult.Connected(connection)), new ScriptedMcpServerProcessStarter(null));

        var result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("mcp://example.com/mcp"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.IsTrue(result.Report!.AnsweredOverHttp);
        Assert.AreEqual(503, result.Report.ResponseCode);
        CollectionAssert.Contains(result.Report.ResponseHeaders.ToArray(), new KeyValuePair<string, string>("Retry-After", "1"));
    }
}
