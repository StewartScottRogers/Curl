using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What a CONNECT-UDP reply refused at its first line shows under <c>-v</c> and fails with (BL-7581), measured with
/// curl 8.24.0's Windows build: the line, then the message, except after an empty line.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow("HTTP/2 200 OK\r\n\r\n", "Invalid response header", "< HTTP/2 200 OK|* Invalid response header")]
    [DataRow("HTTP/1.1 200 O\rK\r\n\r\n", "Carriage return found in header", "< HTTP/1.1 200 O\rK|* Carriage return found in header")]
    [DataRow("\r\n", "Weird server reply", "< ")]
    public async Task ConnectMultiplexedAsync_UdpTunnelReplyIsRefusedAtItsFirstLine_ShowsTheLineAndFailsWithExit8(string reply, string message, string expected)
    {
        var proxy = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        var events = new RecordingTransferEvents();

        var result = await ConnectMultiplexedAsync(TunnelConnector(_ => proxy), TunnelTarget(events), writesErrorMessage: false);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        var fromReply = events.Transcript.SkipWhile(line => !line.StartsWith('<')).Select(line => line.TrimEnd('\r', '\n'));
        Assert.AreEqual(expected, string.Join('|', fromReply));
    }
}
