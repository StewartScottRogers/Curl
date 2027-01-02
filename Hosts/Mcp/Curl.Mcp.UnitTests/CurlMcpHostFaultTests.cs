using System.Text;
using System.Text.Json;
using Curl.Mcp.Protocol.Tools;

namespace Curl.Mcp;

/// <summary>The server as the host composes it, fed faults: a garbled line and the tools-off switch in the test's own folder.</summary>
[TestClass]
[DoNotParallelize]
public sealed class CurlMcpHostFaultTests
{
    private const string Initialize = """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"t","version":"1"}}}""";

    private const string CallVersion = """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"version"}}""";

    private static async Task<(int ExitCode, Dictionary<int, JsonElement> Answers)> ServeAsync(Func<string, string?> environment, params string[] lines)
    {
        using MemoryStream input = new(Encoding.UTF8.GetBytes(string.Join('\n', lines) + "\n"));
        using MemoryStream output = new();
        using StringWriter error = new();
        using McpStdioHost host = CurlMcpHost.Build(environment, input, output, error);

        int exitCode = await host.RunAsync(CancellationToken.None);

        Dictionary<int, JsonElement> answers = Encoding.UTF8.GetString(output.ToArray())
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonDocument.Parse(line).RootElement)
            .ToDictionary(answer => answer.GetProperty("id").GetInt32());
        return (exitCode, answers);
    }

    [TestMethod]
    public async Task Run_GarbledLines_AreDroppedAndTheNextRequestIsAnswered()
    {
        (int exitCode, Dictionary<int, JsonElement> answers) = await ServeAsync(
            _ => null,
            "not json {",
            """{"jsonrpc":"2.0","id":8,"method":"\ud800"}""",
            """{"jsonrpc":"2.0","id":"\udc00","method":"ping"}""",
            """{"jsonrpc":"2.0","id":2,"method":"ping"}""");

        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEquivalent(new[] { 2 }, answers.Keys);
    }

    [TestMethod]
    public async Task Run_ToolsOffSwitchPresent_AnswersEveryToolCallSayingSoAndStillServes()
    {
        string temporary = Directory.CreateTempSubdirectory("curl-mcp-switch-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(temporary, "darkfactory"));
            File.WriteAllText(Path.Combine(temporary, "darkfactory", McpToolOffLineGuard.SwitchFileName), string.Empty);

            (int exitCode, Dictionary<int, JsonElement> answers) = await ServeAsync(name => name == "LOCALAPPDATA" ? temporary : null, Initialize, CallVersion);

            Assert.AreEqual(0, exitCode);
            JsonElement result = answers[3].GetProperty("result");
            Assert.IsTrue(result.GetProperty("isError").GetBoolean());
            StringAssert.StartsWith(result.GetProperty("content")[0].GetProperty("text").GetString(), "Curl's MCP tools (curl-mcp) are off line: ");
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }

    [TestMethod]
    public async Task Run_BadCallTimeout_RefusesToServeBeforeReadingAnyInput()
    {
        using StringWriter error = new();
        using MemoryStream output = new();
        using McpStdioHost host = CurlMcpHost.Build(name => name == McpToolCallTimeLimit.VariableName ? "soon" : null, Stream.Null, output, error);

        await Assert.ThrowsExactlyAsync<McpConfigurationException>(() => host.RunAsync(CancellationToken.None));

        Assert.AreEqual(0, output.Length);
    }
}
