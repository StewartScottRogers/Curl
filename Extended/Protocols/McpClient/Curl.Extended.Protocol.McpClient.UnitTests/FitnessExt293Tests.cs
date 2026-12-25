using Curl.Extended.Protocol.McpClient.Client;
using Curl.Extended.Protocol.McpClient.StreamableHttp;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.McpClient;

/// <summary>EXT-293: MCP cannot ask for part of a result, so <c>-r</c> and <c>-C</c> are refused before the server is used.</summary>
[TestClass]
public sealed class FitnessExt293Tests
{
    [TestMethod]
    public async Task ExecuteAsync_WithAResumeOrARange_FailsWithExit4NamingTheOptionAndWritesNothing()
    {
        (TransferContext Context, string Option)[] partial =
        [
            (new() { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), ResumeFrom = 2 }, "-C/--continue-at"),
            (new() { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), ResumeUploadFromUnknownOffset = true }, "-C/--continue-at"),
            (new() { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), Range = ByteRange.Bounded(0, 1) }, "-r/--range"),
            (new() { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), RangeText = "0-1" }, "-r/--range"),
        ];

        foreach (var (context, option) in partial)
        {
            var result = await ExecuteAsync(context);

            Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
            StringAssert.Contains(result.ErrorMessage, option);
            Assert.AreEqual(0, context.Output.Length);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_WithAResumeFromOffsetZero_UsesTheServer()
    {
        var result = await ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Address), Output = new MemoryStream(), ResumeFrom = 0 });

        Assert.AreNotEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
    }

    private const string Address = "mcp://example.com/mcp";

    private static async Task<TransferResult> ExecuteAsync(TransferContext context)
    {
        var connector = new ScriptedMcpConnector(ConnectResult.Connected(new RecordedConnection(string.Empty)));
        var handler = new McpProtocolHandler(connector, new ScriptedMcpServerProcessStarter(null));
        return await handler.ExecuteAsync(context);
    }
}
