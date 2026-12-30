using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What <see cref="TcpConnector" /> writes and counts of a CONNECT reply it refuses with exit 8 (BL-7581): curl 8.24.0
/// writes a first line that is no HTTP/1.x status line to <c>-i</c> and <c>-D</c> and counts it in <c>%{size_header}</c>
/// before it refuses it, but not one holding a stray carriage return or a NUL byte. Measured on Windows and Linux.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private const string RefusedFirstLineChallenge = "HTTP/1.1 407 Auth\r\nProxy-Authenticate: Digest realm=\"r\", nonce=\"abc\", qop=\"auth\"\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    [DataRow("HTTP/2 200 OK\r\n", "Server: x\r\n\r\n", "Invalid response header")]
    [DataRow("HTTP/2 407 No\r\n", "Proxy-Authenticate: Basic realm=x\r\n\r\n", "Invalid response header")]
    [DataRow("HTTP/3 200 OK\r\n", "Server: x\r\n\r\n", "Invalid response header")]
    [DataRow("HTTP/2 200 OK\n", "Server: x\n\n", "Invalid response header")]
    [DataRow("SSH-2.0-OpenSSH\r\n", "", "Invalid response header")]
    [DataRow("\r\n", "HTTP/1.1 200 OK\r\n\r\n", "Weird server reply")]
    [DataRow("\n", "\n", "Weird server reply")]
    public async Task ConnectAsync_ConnectReplysFirstLineIsNoStatusLine_WritesAndCountsThatLineAndFailsWithExit8(string firstLine, string rest, string message)
    {
        var connector = CreateProxyConnector(new ScriptedConnection(Encoding.Latin1.GetBytes(firstLine + rest)), new FakeTlsProvider());
        var events = new HeadRecordingTransferEvents();

        var result = await ConnectLoggedAsync(connector, PlainTarget with { Events = events });

        CollectionAssert.AreEqual(new[] { firstLine }, events.Heads);
        AssertRefusedConnectReply(result, message, statusCode: 0, headerBytes: firstLine.Length, headerCount: 0);
    }

    [TestMethod]
    [DataRow("HTTP/2 200 O\rK\r\n\r\n", "Carriage return found in header")]
    [DataRow("HTTP/1.1 200 O\rK\r\n\r\n", "Carriage return found in header")]
    [DataRow("HTTP/1.1 200 OK\r\r\n\r\n", "Carriage return found in header")]
    [DataRow("\rHTTP/1.1 200 OK\r\n\r\n", "Carriage return found in header")]
    [DataRow("\r\r\n\r\n", "Carriage return found in header")]
    [DataRow("HTTP/2 200 O\0K\r\n\r\n", "NUL byte in header")]
    [DataRow("HTTP/1.1 200 OK\r\n a\rb\r\n\r\n", "Carriage return found in header")]
    [DataRow("HTTP/1.1 200 OK\r\n a\0b\r\n\r\n", "NUL byte in header")]
    public async Task ConnectAsync_ConnectReplysFirstLineHoldsARefusedByte_WritesAndCountsNothing(string reply, string message)
    {
        var connector = CreateProxyConnector(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), new FakeTlsProvider());
        var events = new HeadRecordingTransferEvents();

        var result = await ConnectLoggedAsync(connector, PlainTarget with { Events = events });

        Assert.IsEmpty(events.Heads);
        AssertRefusedConnectReply(result, message, statusCode: 0, headerBytes: 0, headerCount: 0);
    }

    [TestMethod]
    [DataRow("HTTP/2 200 OK\r\n", "Invalid response header", 15, 0, DisplayName = "a written line replaces the 407's header count")]
    [DataRow("HTTP/1.1 200 O\0K\r\n", "NUL byte in header", 0, 2, DisplayName = "an unwritten line leaves the 407's header count")]
    public async Task ConnectAsync_ReplyAfterA407IsRefusedAtItsFirstLine_KeepsThe407sStatusAndAddsTheWrittenLine(string secondReply, string message, int writtenBytes, int headerCount)
    {
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Digest, new ScriptedConnection(Encoding.Latin1.GetBytes(RefusedFirstLineChallenge + secondReply)));

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        AssertRefusedConnectReply(result, message, statusCode: 407, headerBytes: RefusedFirstLineChallenge.Length + writtenBytes, headerCount);
    }

    [TestMethod]
    [DataRow("HTTP/2 200 OK\r\n", "< HTTP/2 200 OK|* Invalid response header")]
    [DataRow("HTTP/1.1 200 O\0K\r\n", "< HTTP/1.1 200 O\0K|* NUL byte in header")]
    [DataRow("\r\n", "< ")]
    [DataRow("HTTP/1.1 200 OK\r\n a\rb\r\n\r\n", "< HTTP/1.1 200 OK a\rb|* Carriage return found in header")]
    public async Task ConnectAsync_ConnectReplyIsRefusedAtItsFirstLine_ShowsTheLineOnceUnderVerbose(string reply, string expected)
    {
        var connector = CreateProxyConnector(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), new FakeTlsProvider());
        var events = new RecordingTransferEvents();

        await ConnectLoggedAsync(connector, PlainTarget with { Events = events });

        var fromReply = events.Transcript.SkipWhile(line => !line.StartsWith('<')).Select(line => line.TrimEnd('\r', '\n'));
        Assert.AreEqual(expected, string.Join('|', fromReply));
    }

    private void AssertRefusedConnectReply(ConnectResult result, string message, int statusCode, long headerBytes, int headerCount)
    {
        Diagnostics.Assert("header bytes", headerBytes, result.ProxyConnectHeaderBytes);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(statusCode, result.ProxyConnectResponseCode);
        Assert.AreEqual(headerBytes, result.ProxyConnectHeaderBytes);
        Assert.AreEqual(headerCount, result.ConnectReplyHeadersStored);
    }
}
