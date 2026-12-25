using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Nats;

/// <summary>A <c>NATS/1.0 100</c> status (a JetStream idle heartbeat) is not a <c>?request</c>'s reply (BL-7120, ADR-1764).</summary>
[TestClass]
public sealed class NatsRequestInformationalStatusTests
{
    private const string Info = "INFO {\"server_id\":\"x\",\"max_payload\":1024}\r\n";

    private const string Headers = "NATS/1.0 100 Idle Heartbeat\r\n\r\n";

    private static readonly string Heartbeat = $"HMSG _INBOX.t 1 {Headers.Length} {Headers.Length}\r\n{Headers}\r\n";

    [TestMethod]
    public async Task ExecuteAsync_ARequestAnsweredFirstByA100Status_WritesTheLaterReply()
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, Heartbeat, Heartbeat, "MSG _INBOX.t 1 4\r\npong\r\n");
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(connection, output);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("pong", Encoding.UTF8.GetString(output.ToArray()));
        // The server counts a status message towards an UNSUB limit, so a request sets none.
        Assert.DoesNotContain("UNSUB", connection.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ARequestAnsweredOnlyByA100Status_FailsWithExit52()
    {
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(ScriptedConnection.Of(Info, Heartbeat), output);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(0, output.Length);
    }

    private static ValueTask<TransferResult> ExecuteAsync(ScriptedConnection connection, Stream output) =>
        new NatsProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection)), () => "_INBOX.t").ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("nats://example.com/svc?request"), Output = output });
}
