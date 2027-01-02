using System.Text.Json;

namespace Curl.Mcp.Protocol.Server;

[TestClass]
public sealed class McpClientListenerTests
{
    [TestMethod]
    [DataRow("""{"protocolVersion":"2025-06-18","clientInfo":{"name":"host","version":"2.0"}}""", "host 2.0")]
    [DataRow("""{"protocolVersion":"2025-06-18","clientInfo":{"name":7}}""", " ")]
    [DataRow("""{"protocolVersion":"2025-06-18","clientInfo":{"name":"\ud800","version":"1"}}""", "\\ud800 1")]
    [DataRow("""{"protocolVersion":"2025-06-18","clientInfo":"host"}""", null)]
    [DataRow("""{"protocolVersion":"2025-06-18"}""", null)]
    public async Task HandleAsync_TellsTheListenersTheClientsNameAndVersion(string parameters, string? expected)
    {
        RecordingListener listener = new();
        McpInitializeHandler handler = new(new McpServerInfo("curl", "1"), [listener]);

        await handler.HandleAsync(JsonDocument.Parse(parameters).RootElement, CancellationToken.None);

        Assert.AreEqual(expected, listener.Client);
    }

    private sealed class RecordingListener : IMcpMethodHandler, IMcpClientListener
    {
        public string? Client { get; private set; }

        public string Method => "test/listen";

        public void IdentifyClient(string client) => Client = client;

        public ValueTask<JsonElement> HandleAsync(JsonElement? parameters, CancellationToken cancellationToken) => ValueTask.FromResult(default(JsonElement));
    }
}
