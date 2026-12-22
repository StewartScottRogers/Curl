using System.Net.Sockets;
using System.Text;

using Curl.Http2;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-523: an HTTP/2 proxy that resets, refuses or closes a CONNECT stream fails the transfer, exit 56 or 7, instead of
/// ending the whole run with exit 2. The messages were measured with curl 8.24.0 on Windows and Linux (BL-6979 Notes).
/// </summary>
[TestClass]
public sealed class FitnessStd523Tests
{
    private const string ReceiveFailed = "Failure when receiving data from the peer";
    private const string HeaderBeforeStatus = "process_pending_input: nghttp2_session_mem_recv() returned -902:The user callback function failed";
    private const string MissingCloseNotify = "Unexpected TLS EOF (missing close_notify)";

    private static readonly IReadOnlyList<HeaderField> ConnectFields = Http2ProxyTunnelConnection.ConnectHeaderFields("bad.test:443", null, null);

    private static readonly Http2Frame Opened = TcpConnectorTests.StatusHeaders(1, "200");

    // Past the stream's first window, so a write has to read the proxy's frames.
    private static readonly byte[] MoreThanTheWindow = new byte[Http2Settings.DefaultInitialWindowSize + 1];

    [TestMethod]
    [DataRow(Http2ErrorCode.NoError)]
    [DataRow(Http2ErrorCode.RefusedStream)]
    [DataRow(Http2ErrorCode.Cancel)]
    public async Task OpenAsync_WhenTheProxyResetsTheConnectStream_FailsAsAReceive(Http2ErrorCode errorCode) =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(Answering(Http2FrameFactory.CreateRstStream(1, errorCode))));

    [TestMethod]
    public async Task OpenAsync_WhenTheProxyResetsAfterAnInterimStatus_FailsAsAReceive() =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(Answering(TcpConnectorTests.StatusHeaders(1, "100"), Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.RefusedStream))));

    [TestMethod]
    [DataRow(Http2ErrorCode.NoError)]
    [DataRow(Http2ErrorCode.InternalError)]
    public async Task OpenAsync_WhenAGoAwayLeavesTheConnectUnprocessed_FailsAsAReceive(Http2ErrorCode errorCode) =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(Answering(Http2FrameFactory.CreateGoAway(0, errorCode, default))));

    [TestMethod]
    [DataRow(Http2ErrorCode.NoError)]
    [DataRow(Http2ErrorCode.InternalError)]
    public async Task OpenAsync_WhenAGoAwayCoversTheConnect_WaitsForItsStatus(Http2ErrorCode errorCode)
    {
        var (statusCode, tunnel) = await Http2ProxyTunnelConnection.OpenAsync(Answering(Http2FrameFactory.CreateGoAway(1, errorCode, default), Opened), ConnectFields, CancellationToken.None);

        Assert.AreEqual(200, statusCode);
        Assert.IsNotNull(tunnel);
    }

    [TestMethod]
    public async Task OpenAsync_WhenTheReplysFirstFieldIsNotTheStatus_FailsWithNghttp2sCallbackFailure() =>
        Assert.AreEqual(HeaderBeforeStatus, await FailureToOpenAsync(Answering(HeadersOf(new HeaderField("x-note", "b"), new HeaderField(":status", "200")))));

    [TestMethod]
    public async Task OpenAsync_WhenAReplyAfterAnInterimOneHasNoStatus_FailsAsAReceive() =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(Answering(TcpConnectorTests.StatusHeaders(1, "100"), HeadersOf(new HeaderField("x-note", "b")))));

    [TestMethod]
    public async Task OpenAsync_WhenTheReplyHoldsNoField_FailsAsAReceive() =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(Answering(HeadersOf())));

    [TestMethod]
    public async Task OpenAsync_WhenTheStatusIsNoNumber_FailsAsAReceive() =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(Answering(TcpConnectorTests.StatusHeaders(1, "abc"))));

    [TestMethod]
    public async Task OpenAsync_WhenTheProxyBreaksHttp2_FailsAsAReceive() =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(Answering(Http2FrameFactory.CreateSettings([new(Http2SettingIdentifier.EnablePush, 1)]))));

    [TestMethod]
    public async Task OpenAsync_WhenTheHeaderBlockCannotBeDecoded_FailsAsAReceive() =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(Answering(Http2FrameFactory.CreateHeaders(1, new byte[] { 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff }, isEndStream: false, isEndHeaders: true))));

    [TestMethod]
    public async Task OpenAsync_WhenTheProxyEndsItsTlsWithoutCloseNotify_FailsWithTheTlsBuildsMessage() =>
        Assert.AreEqual(MissingCloseNotify, await FailureToOpenAsync(BreakingOff(new MissingCloseNotifyException(MissingCloseNotify))));

    [TestMethod]
    public async Task OpenAsync_WhenTheProxyResetsItsConnection_FailsWithRecvFailure() =>
        Assert.AreEqual(CurlSocketErrorText.ReceiveFailure(ConnectionReset), await FailureToOpenAsync(BreakingOff(ConnectionReset)));

    [TestMethod]
    public async Task OpenAsync_WhenTheReadFailsForAnotherReason_FailsAsAReceive() =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(BreakingOff(new IOException("broken"))));

    [TestMethod]
    public async Task OpenAsync_WhenTheConnectCannotBeSent_FailsWithSendFailure() =>
        Assert.AreEqual(CurlSocketErrorText.SendFailure(ConnectionReset), await FailureToOpenAsync(new ScriptedConnection([]) { ExceptionOnWrite = ConnectionReset }));

    [TestMethod]
    public async Task OpenAsync_WhenTheConnectCannotBeSentAndAnAlertIsWaiting_FailsWithTheAlert() =>
        Assert.AreEqual("alert", await FailureToOpenAsync(new ScriptedConnection([]) { ExceptionOnWrite = ConnectionReset, ReadException = new MissingCloseNotifyException("alert") }));

    [TestMethod]
    public async Task OpenAsync_WhenTheConnectCannotBeSentForAnotherReason_FailsAsAReceive() =>
        Assert.AreEqual(ReceiveFailed, await FailureToOpenAsync(new ScriptedConnection([]) { ExceptionOnWrite = new IOException("broken") }));

    [TestMethod]
    public async Task ReadAsync_WhenTheProxyResetsTheTunnel_GivesTheDataBeforeItThenFailsEveryTime()
    {
        var tunnel = await OpenTunnelAsync(Answering(Opened, Http2FrameFactory.CreateData(1, "abc"u8.ToArray(), isEndStream: false), Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.Cancel)));
        var buffer = new byte[8];

        var read = await tunnel.ReadAsync(buffer, CancellationToken.None);

        Assert.AreEqual("abc", Encoding.ASCII.GetString(buffer, 0, read));
        Assert.AreEqual("HTTP/2 stream 1 reset by server (error 0x8 CANCEL)", await FailureToReadAsync(tunnel));
        Assert.AreEqual("HTTP/2 stream 1 reset by server (error 0x8 CANCEL)", await FailureToReadAsync(tunnel));
        Assert.AreEqual("HTTP/2 stream 1 reset by server (error 0x8 CANCEL)", await FailureToWriteAsync(tunnel, new byte[1]));
    }

    [TestMethod]
    public async Task ReadAsync_WhenTheProxyResetsTheTunnelWithNoError_EndsAndDropsWhatIsWritten()
    {
        var tunnel = await OpenTunnelAsync(Answering(Opened, Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.NoError)));

        Assert.AreEqual(0, await tunnel.ReadAsync(new byte[8], CancellationToken.None));
        await tunnel.WriteAsync(new byte[1], CancellationToken.None);
        Assert.AreEqual(0, await tunnel.ReadAsync(new byte[8], CancellationToken.None));
    }

    [TestMethod]
    public async Task ReadAsync_WhenAGoAwayLeavesTheTunnelUnprocessed_FailsAsARefusedStream() =>
        Assert.AreEqual(
            "HTTP/2 stream 1 reset by server (error 0x7 REFUSED_STREAM)",
            await FailureToReadAsync(await OpenTunnelAsync(Answering(Opened, Http2FrameFactory.CreateGoAway(0, Http2ErrorCode.NoError, default)))));

    [TestMethod]
    public async Task ReadAsync_WhenAGoAwayCoversTheTunnel_GoesOn()
    {
        var tunnel = await OpenTunnelAsync(Answering(Opened, Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.InternalError, default), Http2FrameFactory.CreateData(1, "abc"u8.ToArray(), isEndStream: false)));

        Assert.AreEqual(3, await tunnel.ReadAsync(new byte[8], CancellationToken.None));
    }

    [TestMethod]
    public async Task ReadAsync_WhenTheProxyBreaksHttp2_FailsWithNoMessageOfCurls() =>
        Assert.IsNull(await FailureToReadAsync(await OpenTunnelAsync(Answering(Opened, Http2FrameFactory.CreateSettings([new(Http2SettingIdentifier.EnablePush, 1)])))));

    [TestMethod]
    public async Task WriteAsync_WhenTheProxyResetsTheTunnelWhileTheWindowsAreSpent_FailsWithTheReset() =>
        Assert.AreEqual(
            "HTTP/2 stream 1 reset by server (error 0x8 CANCEL)",
            await FailureToWriteAsync(await OpenTunnelAsync(Answering(Opened, Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.Cancel))), MoreThanTheWindow));

    [TestMethod]
    public async Task WriteAsync_WhenTheProxyResetsTheTunnelWithNoErrorWhileTheWindowsAreSpent_DropsTheRest()
    {
        var tunnel = await OpenTunnelAsync(Answering(Opened, Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.NoError)));

        await tunnel.WriteAsync(MoreThanTheWindow, CancellationToken.None);

        Assert.AreEqual(0, await tunnel.ReadAsync(new byte[8], CancellationToken.None));
    }

    [TestMethod]
    public async Task WriteAsync_WhenTheProxysConnectionFailsWhileTheWindowsAreSpent_FailsAsTheReceiveThatMetIt()
    {
        var reset = await OpenTunnelAsync(BreakingOff(ConnectionReset, Opened));
        var endedWithoutCloseNotify = await OpenTunnelAsync(BreakingOff(new MissingCloseNotifyException(MissingCloseNotify), Opened));

        Assert.AreEqual(CurlSocketErrorText.ReceiveFailure(ConnectionReset), await FailureToWriteAsync(reset, MoreThanTheWindow));
        Assert.AreEqual(MissingCloseNotify, await FailureToWriteAsync(endedWithoutCloseNotify, MoreThanTheWindow));
    }

    [TestMethod]
    public void SslConnectError_WhenTheProxyResetTheTunnelUnderTheHandshake_IsTheResetOnBothBuilds()
    {
        var failure = new IOException("handshake", new HttpProxyTunnelEndedException("HTTP/2 stream 1 reset by server (error 0x8 CANCEL)"));

        Assert.AreEqual("HTTP/2 stream 1 reset by server (error 0x8 CANCEL)", TlsFailureMessages.SchannelSslConnectError(failure));
        Assert.AreEqual("HTTP/2 stream 1 reset by server (error 0x8 CANCEL)", TlsFailureMessages.OpenSslSslConnectError(failure));
    }

    [TestMethod]
    public void SslConnectError_WhenTheProxyClosedTheTunnelUnderTheHandshake_IsEachBuildsOwnText()
    {
        var failure = new HttpProxyTunnelEndedException(null);

        Assert.AreEqual("schannel: failed to receive handshake, SSL/TLS connection failed", TlsFailureMessages.SchannelSslConnectError(failure));
        Assert.AreEqual("TLS connect error: error:00000000:lib(0)::reason(0)", TlsFailureMessages.OpenSslSslConnectError(failure));
    }

    private static IOException ConnectionReset => new("reset", new SocketException((int)SocketError.ConnectionReset));

    private static ScriptedConnection Answering(params Http2Frame[] frames) => new(TcpConnectorTests.ProxyFrames(frames));

    private static ScriptedConnection BreakingOff(IOException failure, params Http2Frame[] frames) =>
        new(TcpConnectorTests.ProxyFrames(frames)) { ExceptionAfterScript = failure };

    private static Http2Frame HeadersOf(params HeaderField[] fields) =>
        Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode(fields), isEndStream: false, isEndHeaders: true);

    private static async Task<Http2ProxyTunnelConnection> OpenTunnelAsync(ScriptedConnection proxy) =>
        (await Http2ProxyTunnelConnection.OpenAsync(proxy, ConnectFields, CancellationToken.None)).Tunnel!;

    private static async Task<string> FailureToOpenAsync(ScriptedConnection proxy) =>
        (await Assert.ThrowsExactlyAsync<Http2ProxyConnectFailedException>(
            async () => await Http2ProxyTunnelConnection.OpenAsync(proxy, ConnectFields, CancellationToken.None))).Message;

    private static async Task<string?> FailureToReadAsync(Http2ProxyTunnelConnection tunnel) =>
        (await Assert.ThrowsExactlyAsync<HttpProxyTunnelEndedException>(
            async () => await tunnel.ReadAsync(new byte[8], CancellationToken.None))).CurlMessage;

    private static async Task<string?> FailureToWriteAsync(Http2ProxyTunnelConnection tunnel, byte[] bytes) =>
        (await Assert.ThrowsExactlyAsync<HttpProxyTunnelEndedException>(
            async () => await tunnel.WriteAsync(bytes, CancellationToken.None))).CurlMessage;
}
