using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// STD-376 of the 2026-12-08T2149 fitness review: a CONNECT reply whose first line is no
/// <c>HTTP/1.0</c> or <c>HTTP/1.1</c> status line is exit 8, <c>Invalid response header</c>, with
/// status 0 (<c>%{http_connect}</c> 000), as curl 8.23.0 reports it.
/// </summary>
[TestClass]
public sealed class FitnessStd376Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("SSH-2.0-OpenSSH\r\n")]
    [DataRow("garbage line\r\n\r\n")]
    [DataRow("HTTP/2 200\r\n\r\n")]
    [DataRow("HTTP/0.9 200 OK\r\n\r\n")]
    [DataRow("HTTP/1.1 2000 OK\r\n\r\n")]
    public async Task ReadReplyAsync_FirstLineIsNoStatusLine_FailsWithInvalidResponseHeaderExit8(string reply)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        Diagnostics.Arrange("reply", reply.Replace("\r\n", "|", StringComparison.Ordinal));

        var result = await HttpProxyTunnel.ReadReplyAsync(connection, CancellationToken.None);

        Diagnostics.Act("failure", $"{result.FailureExitCode} {result.FailureMessage} status {result.StatusCode}");
        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.FailureExitCode);
        Assert.AreEqual("Invalid response header", result.FailureMessage);
        Assert.AreEqual(0, result.StatusCode);
    }

    [TestMethod]
    [DataRow("SSH-2.0-OpenSSH\r\n", "< SSH-2.0-OpenSSH")]
    [DataRow("garbage line\r\n\r\n", "< garbage line")]
    [DataRow("HTTP/2 200\r\n\r\n", "< HTTP/2 200")]
    [DataRow("HTTP/0.9 200 OK\r\n\r\n", "< HTTP/0.9 200 OK")]
    [DataRow("HTTP/1.1 2000 OK\r\n\r\n", "< HTTP/1.1 2000 OK")]
    public async Task ReportReplyFailure_FirstLineIsNoStatusLine_WritesTheLineThenInvalidResponseHeader(string reply, string expectedHeaderLine)
    {
        var events = new RecordingTransferEvents();
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(reply));
        Diagnostics.Arrange("reply", reply.Replace("\r\n", "|", StringComparison.Ordinal));
        var read = await HttpProxyTunnel.ReadReplyAsync(connection, CancellationToken.None);

        ConnectTunnelVerboseLines.ReportReplyHead(events, read.Head.Span, read.StatusCode, null);
        ConnectTunnelVerboseLines.ReportReplyFailure(events, read);

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Assert.AreEqual(2, events.Transcript.Count);
        Assert.AreEqual(expectedHeaderLine, events.Transcript[0].TrimEnd('\r', '\n'));
        Assert.AreEqual("* Invalid response header", events.Transcript[1]);
    }
}
