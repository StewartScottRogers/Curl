using System.Text;
using Curl.Extended.Protocol.SignalR.Transport;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.SignalR.Client;

/// <summary>A hub that closes before the call's Completion fails the transfer with exit 8 (EXT-250, ADR-1749).</summary>
[TestClass]
public sealed class SignalRUnfinishedCallTests
{
    private const string NegotiateBody =
        "{\"connectionToken\":\"t\",\"negotiateVersion\":1,\"availableTransports\":[{\"transport\":\"WebSockets\",\"transferFormats\":[\"Text\"]}]}";

    private static readonly string Upgraded =
        $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {SignalRWebSocketUpgrade.AcceptFor(Convert.ToBase64String(new byte[16]))}\r\n\r\n";

    [TestMethod]
    [DataRow(false, DisplayName = "a hub protocol Close message")]
    [DataRow(true, DisplayName = "a WebSocket Close with status 1011")]
    public async Task ExecuteAsync_HubClosesWithNoCompletion_FailsWithExit8(bool webSocketClose)
    {
        TransferResult result = await ExecuteAsync(webSocketClose, new MemoryStream(), "{\"target\":\"DeleteAll\",\"arguments\":[]}");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("SignalR hub closed the connection before the call completed", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_StreamCutAfterOneItem_KeepsTheItemAndFailsWithExit8()
    {
        MemoryStream output = new();

        TransferResult result = await ExecuteAsync(false, output, "{\"type\":4,\"target\":\"Count\",\"arguments\":[]}", "{\"type\":2,\"invocationId\":\"1\",\"item\":1}");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("1\n", Encoding.UTF8.GetString(output.ToArray()));
    }

    private static ValueTask<TransferResult> ExecuteAsync(bool webSocketClose, MemoryStream output, string data, params string[] records)
    {
        byte[] ending = webSocketClose ? Frame(0x88, "\u0003\u00f3") : Frame(0x81, "{\"type\":7}\u001e");
        ScriptedConnection negotiate = ScriptedConnection.FromText($"HTTP/1.1 200 OK\r\nContent-Length: {NegotiateBody.Length}\r\n\r\n{NegotiateBody}");
        ScriptedConnection webSocket = new([
            .. Encoding.Latin1.GetBytes(Upgraded),
            .. Frame(0x81, "{}\u001e"),
            .. records.SelectMany(record => Frame(0x81, record + "\u001e")),
            .. ending]);
        var connector = new ScriptedConnector(ConnectResult.Connected(negotiate), ConnectResult.Connected(webSocket));
        return new SignalRProtocolHandler(connector, new RepeatingRandomSource(0)).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("signalr://example.com/hub"),
            Output = output,
            PostData = new ReadOnlyMemory<byte>(Encoding.UTF8.GetBytes(data)),
        });
    }

    private static byte[] Frame(byte first, string payload)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(payload);
        return [first, (byte)bytes.Length, .. bytes];
    }
}
