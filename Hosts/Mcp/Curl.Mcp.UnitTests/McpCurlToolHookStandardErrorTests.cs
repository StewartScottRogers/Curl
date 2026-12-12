namespace Curl.Mcp;

/// <summary>
/// Pins that a hook's notice reaches the <c>curl</c> tool's <c>standardError</c>, as the console's reaches stderr, and not the
/// MCP host process's own standard error (BL-6737, ADR-1634): <c>--oauth2-device</c>'s sign-in line.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class McpCurlToolHookStandardErrorTests
{
    private const string Json = "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {0}\r\nConnection: close\r\n\r\n{1}";

    [TestMethod]
    public async Task RunAsync_Oauth2Device_ShowsTheSignInLineInTheToolsStandardError()
    {
        const string device = "{\"device_code\":\"DC\",\"user_code\":\"WDJB-MJHT\",\"verification_uri\":\"https://example.com/device\",\"expires_in\":1800,\"interval\":1}";
        const string token = "{\"access_token\":\"TOK\",\"token_type\":\"Bearer\",\"expires_in\":3600}";
        ScriptedHttpTcpDialer server = new(Reply(device), Reply(token), "HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok");
        McpCurlTool tool = new(new InProcessCurlCommandRunner(server), McpConfinementRoot.NotConfigured, new McpResponseCap(256), CurlMcpHost.ExtensionOptionsFor(_ => null));

        McpCurlToolResult result = await tool.RunAsync(
            ["-sS", "-m", "20", "--oauth2-device", "http://127.0.0.1:18766/token", "--oauth2-device-url", "http://127.0.0.1:18766/device", "--oauth2-client-id", "cid", "--oauth2-token-cache", "", "http://127.0.0.1:18766/api"],
            null,
            TestContext.CancellationToken);

        Assert.AreEqual(0, result.ExitCode, result.Failure?.Text ?? result.StandardError?.Content);
        Assert.AreEqual("ok", result.StandardOutput!.Content);
        Assert.AreEqual("To sign in, open https://example.com/device and enter the code WDJB-MJHT\n", result.StandardError!.Content);
    }

    public TestContext TestContext { get; set; } = null!;

    private static string Reply(string body) => string.Format(System.Globalization.CultureInfo.InvariantCulture, Json, body.Length, body);
}
