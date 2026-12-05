using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// STD-260 of the outside fitness review of 2026-12-02: a CONNECT reply whose header line holds no colon.
/// Measured with curl 8.23.0 through a loopback proxy answering <c>HTTP/1.1 200 OK</c> then <c>bad header</c>:
/// for http, https, ws and wss the transfer fails with exit 43, <c>Invalid response header</c>, with
/// <c>%{http_connect}</c> 200 and <c>%{size_header}</c> 17 (the head before the line); for ftp, imap, telnet, dict, gopher
/// and rtsp the line is skipped, the tunnel is kept and <c>%{size_header}</c> is 31, the whole head.
/// </summary>
[TestClass]
public sealed class HttpProxyTunnelReplyNoColonHeaderTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nbad header\r\n\r\n", 200, "HTTP/1.1 200 OK\r\n")]
    [DataRow("HTTP/1.1 407 No\r\nbad\r\n\r\n", 407, "HTTP/1.1 407 No\r\n")]
    [DataRow("HTTP/1.1 200 OK\r\nA: b\r\nbad\r\n\r\n", 200, "HTTP/1.1 200 OK\r\nA: b\r\n")]
    public async Task ReadReplyAsync_AfterAStatusLineAHeaderLineWithoutColon_FailsWithExit43KeepingStatusAndHead(string reply, int statusCode, string head)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        Diagnostics.Arrange("reply", reply.Replace("\r\n", "|", StringComparison.Ordinal));

        var result = await HttpProxyTunnel.ReadReplyAsync(connection, forConnectUdp: false, ignoresHeaderLinesWithoutColon: false, CancellationToken.None);

        Diagnostics.Act("failure message", result.FailureMessage);
        Assert.AreEqual(CurlExitCode.BadFunctionArgument, result.FailureExitCode);
        Assert.AreEqual(HttpProxyTunnel.InvalidResponseHeader, result.FailureMessage);
        Assert.AreEqual(statusCode, result.StatusCode);
        Assert.AreEqual(head, Encoding.Latin1.GetString(result.Head.Span));
    }

    [TestMethod]
    public async Task ReadReplyAsync_AfterAStatusLineAHeaderLineWithoutColonWhenIgnored_ReadsOnToTheCompleteReply()
    {
        const string reply = "HTTP/1.1 200 OK\r\nbad header\r\n\r\n";
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));

        var result = await HttpProxyTunnel.ReadReplyAsync(connection, forConnectUdp: false, ignoresHeaderLinesWithoutColon: true, CancellationToken.None);

        Diagnostics.Act("status code", result.StatusCode);
        Assert.IsNull(result.FailureMessage);
        Assert.IsTrue(result.OpensTunnel);
        Assert.AreEqual(reply, Encoding.Latin1.GetString(result.Head.Span));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReadReplyAsync_AfterAFirstLineThatIsNoStatusLineAHeaderLineWithoutColon_FailsWithExit8WhetherOrNotIgnored(bool ignores)
    {
        // Upstream test750, measured with curl 8.23.0: "<html>" then "bad" is exit 8 for http and ftp alike, status 0.
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("<html>\r\nbad\r\n\r\n"));

        var result = await HttpProxyTunnel.ReadReplyAsync(connection, forConnectUdp: false, ignores, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.FailureExitCode);
        Assert.AreEqual(HttpProxyTunnel.InvalidResponseHeader, result.FailureMessage);
        Assert.AreEqual(0, result.StatusCode);
    }
}
