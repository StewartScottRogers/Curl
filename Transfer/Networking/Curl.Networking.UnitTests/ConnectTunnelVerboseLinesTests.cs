using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins <see cref="ConnectTunnelVerboseLines" />'s edges the <see cref="TcpConnector" /> cases in
/// <c>TcpConnectorTests.ProxyAuthVerbose</c> do not reach: a head with no final line feed, replies
/// that refuse nothing, and the schemes named before a CONNECT (BL-863).
/// </summary>
[TestClass]
public sealed class ConnectTunnelVerboseLinesTests
{
    private const string Establishing = "* Establishing HTTP proxy tunnel to example.test:80";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void ReportReplyHead_ReportsALastLineWithoutALineFeedWhole()
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Bytes("reply head", "HTTP/1.1 407 X\r\nProxy-Authenticate: Basic, basic\tx, Basicx, Digest"u8);
        Diagnostics.Arrange("status code", 407);
        Diagnostics.Arrange("authorization sent", "Basic dTpw");

        ConnectTunnelVerboseLines.ReportReplyHead(events, "HTTP/1.1 407 X\r\nProxy-Authenticate: Basic, basic\tx, Basicx, Digest"u8, 407, "Basic dTpw");

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("transcript line count", 4, events.Transcript.Count);
        CollectionAssert.AreEqual(
            new[]
            {
                "< HTTP/1.1 407 X",
                "< Proxy-Authenticate: Basic, basic\tx, Basicx, Digest",
                "* Basic authentication problem, ignoring.",
                "* Basic authentication problem, ignoring.",
            },
            events.Transcript);
    }

    [TestMethod]
    [DataRow(200, "Basic dTpw", DisplayName = "not a 407")]
    [DataRow(407, "NTLM TlRM", DisplayName = "an NTLM value goes on")]
    [DataRow(407, null, DisplayName = "nothing sent")]
    public void ReportReplyHead_ReportsNoProblemWhenTheReplyDoesNotRefuseABasicOrDigestValue(int statusCode, string? authorization)
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("status code", statusCode);
        Diagnostics.Arrange("authorization sent", authorization ?? "null");

        ConnectTunnelVerboseLines.ReportReplyHead(events, "HTTP/1.1 407 X\r\nProxy-Authenticate: Basic\r\nNo colon here\r\n\r\n"u8, statusCode, authorization);

        var anyProblemLine = events.Transcript.Any(line => line.StartsWith("* ", StringComparison.Ordinal));
        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("any problem line", false, anyProblemLine);
        Assert.IsFalse(events.Transcript.Any(line => line.StartsWith("* ", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 Connection established\r\nContent-Length: 5\r\n\r\n", 200, false, "* Ignoring Content-Length in CONNECT 200 response", DisplayName = "a 200, measured")]
    [DataRow("HTTP/1.1 200 Connection established\r\nTransfer-Encoding: chunked\r\n\r\n", 200, false, "* Ignoring Transfer-Encoding in CONNECT 200 response", DisplayName = "a chunked 200, measured")]
    [DataRow("HTTP/1.1 299 Fine\r\ncontent-length: 5\r\n\r\n", 299, false, "* Ignoring Content-Length in CONNECT 299 response", DisplayName = "a 299, measured")]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nContent-Length: 5\r\n\r\n", 101, true, "* Ignoring Content-Length in CONNECT-UDP 101 response", DisplayName = "CONNECT-UDP 101")]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nTransfer-Encoding: chunked\r\n\r\n", 101, true, "* Ignoring Transfer-Encoding in CONNECT-UDP 101 response", DisplayName = "CONNECT-UDP chunked 101")]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\n", 200, true, "* Ignoring Content-Length in CONNECT-UDP 200 response", DisplayName = "CONNECT-UDP 200")]
    [DataRow("HTTP/1.1 200 OK\r\nTRANSFER-ENCODING: gzip\r\n\r\n", 200, true, "* Ignoring Transfer-Encoding in CONNECT-UDP 200 response", DisplayName = "CONNECT-UDP 200 any encoding")]
    public void ReportReplyHead_WritesTheIgnoringLineAfterABodyFieldTheStatusIgnores(string head, int statusCode, bool forConnectUdp, string expected)
    {
        // Measured (BL-1399): the line comes right after the field's line, before the empty one.
        var events = new RecordingTransferEvents();
        var lines = head.Split("\r\n");
        Diagnostics.Arrange("head", head.Replace("\r\n", "\\r\\n", StringComparison.Ordinal));
        Diagnostics.Arrange("status code", statusCode);
        Diagnostics.Arrange("for CONNECT-UDP", forConnectUdp);

        ConnectTunnelVerboseLines.ReportReplyHead(events, System.Text.Encoding.Latin1.GetBytes(head), statusCode, null, digestNonceIsStale: false, forConnectUdp);

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("ignoring line", expected, events.Transcript.Count > 2 ? events.Transcript[2] : "(missing)");
        CollectionAssert.AreEqual(new[] { "< " + lines[0], "< " + lines[1], expected, "< " }, events.Transcript);
    }

    [TestMethod]
    [DataRow(101, false, DisplayName = "a 101 to CONNECT")]
    [DataRow(407, true, DisplayName = "a 407 to CONNECT-UDP")]
    public void ReportReplyHead_WritesNoIgnoringLineWhenTheStatusReadsTheBodyFields(int statusCode, bool forConnectUdp)
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("status code", statusCode);
        Diagnostics.Arrange("for CONNECT-UDP", forConnectUdp);

        ConnectTunnelVerboseLines.ReportReplyHead(events, "HTTP/1.1 101 X\r\nContent-Length: 0\r\nX-Length: 1\r\n\r\n"u8, statusCode, null, digestNonceIsStale: false, forConnectUdp);

        var anyIgnoringLine = events.Transcript.Any(line => line.StartsWith("* ", StringComparison.Ordinal));
        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("any ignoring line", false, anyIgnoringLine);
        Assert.IsFalse(events.Transcript.Any(line => line.StartsWith("* ", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ReportReplyHead_RestOfTheHeadStartingWithABareLineFeed_WritesThatLineFeedAsALineOfItsOwn()
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("head", "HTTP/1.1 200 X\\r\\n\\nX-A: 1\\r\\n\\r\\n");

        ConnectTunnelVerboseLines.ReportReplyHead(events, "HTTP/1.1 200 X\r\n\nX-A: 1\r\n\r\n"u8, 200, null);

        string[] expected = ["< HTTP/1.1 200 X", "< ", "< X-A: 1", "< "];
        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("transcript", string.Join(" | ", expected), string.Join(" | ", events.Transcript));
        CollectionAssert.AreEqual(expected, events.Transcript.ToArray());
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nX: a\r\n b\r\n\r\n", "< HTTP/1.1 200 OK|< X: a b|< ", DisplayName = "CRLF, one space")]
    [DataRow("HTTP/1.1 200 OK\nX: a\n \t b\n c\n\n", "< HTTP/1.1 200 OK|< X: a b c|< ", DisplayName = "LF, mixed blanks, two continuations")]
    [DataRow("HTTP/1.1 200 OK\r\nX: a\r\n b", "< HTTP/1.1 200 OK|< X: a b", DisplayName = "head cut off in a continuation")]
    public void ReportReplyHead_ObsoleteFoldedHeader_WritesItAsOneLine(string head, string expectedTranscript)
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("head", head);

        ConnectTunnelVerboseLines.ReportReplyHead(events, System.Text.Encoding.Latin1.GetBytes(head), 200, null);

        Diagnostics.Act("transcript", string.Join("|", events.Transcript));
        Assert.AreEqual(expectedTranscript, string.Join("|", events.Transcript));
    }

    [TestMethod]
    public void ReportReplyFailure_FailedReplies_WriteEachFailureMessageAndNothingForAReplyThatDidNotFail()
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("replies", "four failed replies and one 407 that did not fail");

        ConnectTunnelVerboseLines.ReportReplyFailure(events, HttpProxyTunnelReply.Failed("Proxy CONNECT aborted"));
        ConnectTunnelVerboseLines.ReportReplyFailure(events, new HttpProxyTunnelReply(407, null));
        ConnectTunnelVerboseLines.ReportReplyFailure(events, HttpProxyTunnelReply.Failed("Unsupported Content-Length value") with { FailureExitCode = CurlExitCode.WeirdServerReply });
        ConnectTunnelVerboseLines.ReportReplyFailure(events, HttpProxyTunnelReply.Failed("Recv failure: Connection was reset"));
        ConnectTunnelVerboseLines.ReportReplyFailure(events, HttpProxyTunnelReply.Failed("CONNECT response too large"));

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("transcript line count", 4, events.Transcript.Count);
        CollectionAssert.AreEqual(
            new[] { "* Proxy CONNECT aborted", "* Unsupported Content-Length value", "* Recv failure: Connection was reset", "* CONNECT response too large" },
            events.Transcript);
    }

    [TestMethod]
    public async Task ReportReplyFailure_ReplyHeadCutShort_WritesProxyConnectAbortedAfterTheLinesRead()
    {
        var events = new RecordingTransferEvents();
        // Measured with Record-CurlExchange.ps1 -ResetAfterResponse: * Proxy CONNECT aborted (BL-1455 Notes).
        var connection = new ScriptedConnection("HTTP/1.1 200 OK\r\n"u8.ToArray())
        {
            ExceptionAfterScript = new IOException("Unable to read data from the transport connection.", new SocketException((int)SocketError.ConnectionReset)),
        };
        Diagnostics.Bytes("scripted reply before the reset", "HTTP/1.1 200 OK\r\n"u8);
        Diagnostics.Arrange("failure after the script", "IOException wrapping a connection reset");
        HttpProxyTunnelReply reply;
        using (Diagnostics.Phase("read reply"))
        {
            reply = await HttpProxyTunnel.ReadReplyAsync(connection, CancellationToken.None);
        }

        ConnectTunnelVerboseLines.ReportReplyHead(events, reply.Head.Span, reply.StatusCode, null);
        ConnectTunnelVerboseLines.ReportReplyFailure(events, reply);

        Diagnostics.Act("reply status code", reply.StatusCode);
        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("last transcript line", "* Proxy CONNECT aborted", events.Transcript[^1]);
        Assert.AreEqual("* Proxy CONNECT aborted", events.Transcript[^1]);
    }

    [TestMethod]
    [DataRow(null, "* chunk reading DONE", DisplayName = "the body ended")]
    [DataRow("chunk hex-length char not a hex digit: 0x7a", "* chunk hex-length char not a hex digit: 0x7a", DisplayName = "a parser message")]
    [DataRow("Proxy CONNECT aborted", "* Proxy CONNECT aborted", DisplayName = "cut short")]
    [DataRow(HttpProxyTunnelChunkedBody.ReceiveFailureMessage, null, DisplayName = "a receive failure")]
    public void ReportChunkedBodyEnd_ReportsWhatCurlWrites(string? failure, string? expected)
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("failure", failure ?? "null");
        Diagnostics.Arrange("expected line", expected ?? "null");

        ConnectTunnelVerboseLines.ReportChunkedBodyEnd(events, failure);

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("transcript line count", expected is null ? 0 : 1, events.Transcript.Count);
        CollectionAssert.AreEqual(expected is null ? Array.Empty<string>() : new[] { expected }, events.Transcript);
    }

    [TestMethod]
    [DataRow("NTLM TlRM", false, "* Proxy auth using NTLM with user 'u'", DisplayName = "an NTLM value")]
    [DataRow("Negotiate YII", false, "* Proxy auth using Negotiate with user 'u'", DisplayName = "a Negotiate value, as curl 8.24.0 names it")]
    [DataRow(null, true, null, DisplayName = "--proxy-digest answering a challenge with nothing")]
    [DataRow("Basic dTpw", false, "* Proxy auth using Basic with user 'u'", DisplayName = "a Basic value")]
    [DataRow("Digest username=u", false, "* Proxy auth using Digest with user 'u'", DisplayName = "a Digest value")]
    [DataRow("Bearer abc", false, null, DisplayName = "a value of another scheme")]
    public void ReportBeforeConnect_NamesTheSchemeCurlNames(string? authorization, bool answersChallenge, string? expected)
    {
        var events = new RecordingTransferEvents();
        var request = new HttpAuthRequest("CONNECT", CurlUrl.Parse("http://127.0.0.1:18602/"), "example.test:80", new NetworkCredential("u", "p"), null, HttpAuthSchemes.Digest, IsProxy: true);
        Diagnostics.Arrange("authorization", authorization ?? "null");
        Diagnostics.Arrange("answers challenge", answersChallenge);
        Diagnostics.Arrange("expected scheme line", expected ?? "null");

        ConnectTunnelVerboseLines.ReportBeforeConnect(events, request, authorization, answersChallenge);

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("transcript line count", expected is null ? 1 : 2, events.Transcript.Count);
        CollectionAssert.AreEqual(expected is null ? new[] { Establishing } : new[] { expected, Establishing }, events.Transcript);
    }

    [TestMethod]
    public void ReportBeforeConnect_WithDigestAndNoUser_NamesNoScheme()
    {
        var events = new RecordingTransferEvents();
        var request = new HttpAuthRequest("CONNECT", CurlUrl.Parse("http://127.0.0.1:18602/"), "example.test:80", null, null, HttpAuthSchemes.Digest, IsProxy: true);
        Diagnostics.Arrange("credential", "null");
        Diagnostics.Arrange("schemes", "Digest");

        ConnectTunnelVerboseLines.ReportBeforeConnect(events, request, null, answersChallenge: false);

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("transcript line count", 1, events.Transcript.Count);
        CollectionAssert.AreEqual(new[] { Establishing }, events.Transcript);
    }

    [TestMethod]
    public void ReportBeforeConnect_WithASentValueAndNoCredential_NamesAnEmptyUser()
    {
        var events = new RecordingTransferEvents();
        var request = new HttpAuthRequest("CONNECT", CurlUrl.Parse("http://127.0.0.1:18602/"), "example.test:80", null, null, HttpAuthSchemes.Ntlm, IsProxy: true);
        Diagnostics.Arrange("credential", "null");
        Diagnostics.Arrange("authorization sent", "NTLM TlRM");

        ConnectTunnelVerboseLines.ReportBeforeConnect(events, request, "NTLM TlRM", answersChallenge: false);

        Diagnostics.Act("transcript", string.Join(" | ", events.Transcript));
        Diagnostics.Assert("transcript line count", 2, events.Transcript.Count);
        CollectionAssert.AreEqual(new[] { "* Proxy auth using NTLM with user ''", Establishing }, events.Transcript);
    }
}
