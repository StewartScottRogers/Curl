using System.Net.Sockets;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-262 of the outside fitness review of 2026-12-02: a proxy that sends junk and then resets the
/// connection during CONNECT. Measured with curl 8.23.0 on Windows against a loopback proxy that reads
/// part of the CONNECT request, writes <c>garbage garbage</c> four times (with or without a final CRLF)
/// and closes with a zero linger: for http and https targets alike curl prints
/// <c>curl: (56) Recv failure: Connection was reset</c>, because the reset discards what had arrived.
/// The reader takes one byte at a time, so it can see the first bytes before the reset; it must word
/// the reset as curl does while the first line has not ended.
/// </summary>
[TestClass]
public sealed class HttpProxyTunnelResetAfterJunkTests
{
    private static IOException ResetFailure() =>
        new("Unable to read data from the transport connection.", new SocketException((int)SocketError.ConnectionReset));

    [TestMethod]
    [DataRow("g")]
    [DataRow("garbage garbage")]
    [DataRow("HTTP/1.1 200 O")]
    public async Task ReadReplyAsync_WhenTheConnectionResetsInsideTheFirstLine_ReturnsTheRecvFailure(string junk)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(junk)) { ExceptionAfterScript = ResetFailure() };

        var result = await HttpProxyTunnel.ReadReplyAsync(connection, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.RecvError, result.FailureExitCode);
        Assert.AreEqual(CurlSocketErrorText.ReceiveFailure(ResetFailure()), result.FailureMessage);
        Assert.IsTrue(result.Head.IsEmpty);
    }

    [TestMethod]
    public async Task ReadReplyAsync_WhenTheConnectionResetsAfterTheFirstLineEnded_StillReturnsProxyConnectAborted()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nA: b")) { ExceptionAfterScript = ResetFailure() };

        var result = await HttpProxyTunnel.ReadReplyAsync(connection, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.RecvError, result.FailureExitCode);
        Assert.AreEqual("Proxy CONNECT aborted", result.FailureMessage);
    }

    [TestMethod]
    public async Task ReadReplyAsync_WhenTheFailureInsideTheFirstLineIsNoSocketError_LetsTheExceptionEscape()
    {
        var connection = new ScriptedConnection("garbage"u8.ToArray()) { ExceptionAfterScript = new IOException("The stream was closed.") };

        await Assert.ThrowsExactlyAsync<IOException>(
            async () => await HttpProxyTunnel.ReadReplyAsync(connection, CancellationToken.None));
    }
}
