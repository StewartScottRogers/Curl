using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins the <c>-v</c> lines of an HTTP/1.0 reply head and their places, as curl 8.24.0 writes them (measured, BL-7459).
/// </summary>
[TestClass]
public sealed class WsHttp10LineTests
{
    private const string Close = "* HTTP 1.0, assume close after body";

    private const string Keep = "* HTTP/1.0 connection set to keep alive";

    private const string Ok = "HTTP/1.0 200 OK\r\n";

    [TestMethod]
    [DataRow("ws", Ok + "A: 1\r\n\r\n", Close + "|< " + Ok + "|< A: 1\r\n|* Refused WebSocket upgrade: 200|< \r\n")]
    [DataRow("wss", Ok + "\r\n", Close + "|< " + Ok + "|* Refused WebSocket upgrade: 200|< \r\n")]
    [DataRow("ws", Ok + "A: 1\r\nConnection: keep-alive\r\n\r\n", Close + "|< " + Ok + "|< A: 1\r\n|" + Keep + "|< Connection: keep-alive\r\n|* Refused WebSocket upgrade: 200|< \r\n")]
    [DataRow("ws", Ok + "Connection: close\r\n\r\n", Close + "|< " + Ok + "|< Connection: close\r\n|* Refused WebSocket upgrade: 200|< \r\n")]
    [DataRow("ws", "HTTP/1.0 103 E\r\n\r\n" + Ok + "\r\n", Close + "|< HTTP/1.0 103 E\r\n|< \r\n|" + Close + "|< " + Ok + "|* Refused WebSocket upgrade: 200|< \r\n")]
    [DataRow("ws", "HTTP/1.1 200 OK\r\nConnection: keep-alive\r\nContent-Length: 0\r\n\r\n", "< HTTP/1.1 200 OK\r\n|< Connection: keep-alive\r\n|< Content-Length: 0\r\n|* Refused WebSocket upgrade: 200|< \r\n")]
    public async Task ExecuteAsync_RefusedUpgrade_WritesTheHttp10LinesWhereCurlDoes(string scheme, string reply, string shown)
    {
        var events = new RecordingTransferEvents();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), null)), new RecordingAuthenticator(), new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(scheme + "://h/"), Output = new MemoryStream(), Events = events })
            .AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        List<string> lines = [.. events.Transcript];
        int first = lines.FindIndex(line => line == Close || line.StartsWith("< HTTP/", StringComparison.Ordinal));
        int closing = lines.FindIndex(line => line.Contains("onnection #", StringComparison.Ordinal));
        Assert.AreEqual(shown, string.Join('|', lines[first..closing]));
    }
}
