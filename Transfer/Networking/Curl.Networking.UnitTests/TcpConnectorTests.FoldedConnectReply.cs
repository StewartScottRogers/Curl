using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins a CONNECT reply with a folded line: the header output gets curl 8.24.0's unfolded bytes, the status line's too
/// (BL-7623). <c>-D -</c> and <c>-i</c> are both this output.
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\n folded\r\nX: y\r\n\r\n", "HTTP/1.1 200 OK folded\r\nX: y\r\n\r\n", DisplayName = "a folded status line")]
    [DataRow("HTTP/1.1 200 OK\r\n\tfolded\r\n more\r\n\r\n", "HTTP/1.1 200 OK folded more\r\n\r\n", DisplayName = "a status line folded twice")]
    [DataRow("HTTP/1.1 200 OK\r\nX: y\r\n z\r\n\r\n", "HTTP/1.1 200 OK\r\nX: y z\r\n\r\n", DisplayName = "a folded later line")]
    public async Task ConnectAsync_WhenTheReplyHasAFoldedLine_WritesTheUnfoldedHead(string reply, string written)
    {
        var events = new HeadRecordingTransferEvents();
        var proxyConnection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        var connector = CreateProxyConnector(proxyConnection, new FakeTlsProvider());

        var result = await connector.ConnectAsync(PlainTarget with { Events = events }, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(written, string.Concat(events.Heads));
        Assert.AreEqual((long)written.Length, result.ProxyConnectHeaderBytes);
    }
}
