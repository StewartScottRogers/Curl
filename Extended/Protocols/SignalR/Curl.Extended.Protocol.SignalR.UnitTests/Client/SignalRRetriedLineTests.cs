using System.Text;
using Curl.Extended.Protocol.SignalR.Transport;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.SignalR.Client;

/// <summary>
/// Hub calls and stream items are declared unrepeatable, so <c>--retry</c> keeps them and the repeat appends; a call's
/// result is not, since repeating the call asks for it again (ADR-1750).
/// </summary>
[TestClass]
public sealed class SignalRRetriedLineTests
{
    private const string NegotiateBody =
        "{\"connectionToken\":\"t\",\"negotiateVersion\":1,\"availableTransports\":[{\"transport\":\"WebSockets\",\"transferFormats\":[\"Text\"]}]}";

    private static readonly string Upgraded =
        $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {SignalRWebSocketUpgrade.AcceptFor(Convert.ToBase64String(new byte[16]))}\r\n\r\n";

    [TestMethod]
    [DataRow(null, "{\"type\":1,\"target\":\"Tick\",\"arguments\":[1]}", "[\"Tick\",1]\n[\"Tick\",1]\n", DisplayName = "a hub call is kept")]
    [DataRow("{\"type\":4,\"target\":\"Count\"}", "{\"type\":2,\"invocationId\":\"1\",\"item\":7}", "7\n7\n", DisplayName = "a stream item is kept")]
    [DataRow("{\"target\":\"Add\"}", "{\"type\":3,\"invocationId\":\"1\",\"result\":3}", "3\n", DisplayName = "a call's result is not")]
    public async Task ExecuteAsync_Retried_KeepsOnlyWhatARepeatCannotFetchAgain(string? data, string record, string expected)
    {
        using RetriedOutputStream output = new();

        await ExecuteAsync(output, data, record);
        output.CutBackForRetry();
        await ExecuteAsync(output, data, record);

        Assert.AreEqual(expected, output.Text);
    }

    private static ValueTask<TransferResult> ExecuteAsync(Stream output, string? data, string record)
    {
        ScriptedConnection negotiate = ScriptedConnection.FromText($"HTTP/1.1 200 OK\r\nContent-Length: {NegotiateBody.Length}\r\n\r\n{NegotiateBody}");
        ScriptedConnection webSocket = new([
            .. Encoding.Latin1.GetBytes(Upgraded),
            .. Frame("{}\u001e"),
            .. Frame(record + "\u001e"),
            .. Frame("{\"type\":7}\u001e")]);
        var connector = new ScriptedConnector(ConnectResult.Connected(negotiate), ConnectResult.Connected(webSocket));
        return new SignalRProtocolHandler(connector, new RepeatingRandomSource(0)).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("signalr://example.com/hub"),
            Output = output,
            PostData = data is null ? (ReadOnlyMemory<byte>?)null : new ReadOnlyMemory<byte>(Encoding.UTF8.GetBytes(data)),
        });
    }

    private static byte[] Frame(string payload)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(payload);
        return [0x81, (byte)bytes.Length, .. bytes];
    }
}
