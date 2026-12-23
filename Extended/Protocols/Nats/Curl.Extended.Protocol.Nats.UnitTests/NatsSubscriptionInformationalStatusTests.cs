using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Nats;

/// <summary>A subscription neither writes nor counts a <c>NATS/1.0 100</c> status, and answers its flow control (BL-7132, ADR-1777).</summary>
[TestClass]
public sealed class NatsSubscriptionInformationalStatusTests
{
    private const string Info = "INFO {\"max_payload\":1048576}\r\n";

    [TestMethod]
    [DataRow("a 1", "NATS/1.0 100 Idle Heartbeat\r\n\r\n", null)]
    [DataRow("a 1 $JS.FC.x", "NATS/1.0 100 FlowControl Request\r\n\r\n", "PUB $JS.FC.x 0\r\n\r\n")]
    [DataRow("a 1", "NATS/1.0 100 Idle Heartbeat\r\nNats-Consumer-Stalled: $JS.FC.y\r\n\r\n", "PUB $JS.FC.y 0\r\n\r\n")]
    public async Task ExecuteAsync_ASubscriptionGivenA100Status_WritesOnlyThePublishedMessages(string target, string headers, string? answer)
    {
        ScriptedConnection connection = ScriptedConnection.Of(Info, $"HMSG {target} {headers.Length} {headers.Length}\r\n{headers}\r\n", "MSG a 1 2\r\nhi\r\n");
        MemoryStream output = new();

        TransferResult result = await new NatsProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection)), () => "_INBOX.t").ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("nats://example.com/a?count=1"), Output = output });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hi\n", Encoding.UTF8.GetString(output.ToArray()));
        // The server counts a status message towards an UNSUB limit, so a subscription sets none.
        Assert.DoesNotContain("UNSUB", connection.Sent);
        Assert.AreEqual(answer is not null, connection.Sent.Contains("PUB ", StringComparison.Ordinal));
        Assert.Contains(answer ?? "PING", connection.Sent);
    }
}
