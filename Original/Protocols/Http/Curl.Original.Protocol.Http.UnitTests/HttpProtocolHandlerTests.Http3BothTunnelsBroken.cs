using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins how <c>--http3</c> ends through a proxy that breaks both the CONNECT-UDP tunnel and the CONNECT one: the QUIC attempt's
/// exit code unless the transfer's clock ended the TCP one (BL-7627), the TCP attempt's message, and both attempts' connections and reply bytes. curl 8.24.0 gave the same in 20 runs of
/// each of 24 ways to break them, on Windows and Linux (BL-7603).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private static readonly ConnectTimings ProxyConnectedTimings = new(1, 2, 3, null);

    [TestMethod]
    public async Task ExecuteAsync_Http3ThroughAProxyThatBreaksBothTunnels_EndsWithQuicsExitTcpsMessageAndBothCounts()
    {
        QueueConnector connector = new(TunnelFailure(CurlExitCode.SslConnectError, "TLS connect error", ProxyConnectedTimings));
        connector.MultiplexedResults.Enqueue(MultiplexedConnectResult.Failed(CurlExitCode.RecvError, "Recv failure: Connection was reset")
            .WithConnectReply(200, 2, 52)
            .WithTcpConnectedBeforeFailure(true));

        TransferResult result = await Handler(connector).ExecuteAsync(Http3Context(
            "https://example.test/", new MemoryStream(), options: ThroughProxy(ProxyKind.Http), version: HttpVersionPreference.Http3));

        WriteResult(result);
        Assert.AreEqual((CurlExitCode.RecvError, "TLS connect error"), (result.ExitCode, result.ErrorMessage));
        Assert.AreEqual((2, 104L, 200), (result.Report!.ConnectionCount, result.Report.HeaderSize, result.Report.ProxyConnectResponseCode));
    }

    [TestMethod]
    [DataRow(true, 2, DisplayName = "the QUIC attempt timed out on the proxy")]
    [DataRow(false, 1, DisplayName = "the QUIC attempt never reached the proxy")]
    public void AfterQuicFailed_ThroughAProxy_CountsTheQuicAttemptThatReachedIt(bool quicReachedIt, int expected)
    {
        ConnectResult quic = quicReachedIt
            ? TunnelFailure(CurlExitCode.OperationTimedOut, "timed out", new ConnectTimings(1, 2, null, null))
            : ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused");

        ConnectResult result = HttpProtocolHandler.AfterQuicFailed(TunnelTarget(), quic, TunnelFailure(CurlExitCode.SslConnectError, "tcp", ProxyConnectedTimings), false, false);

        Diagnostics.Assert("both attempts' connections", expected, result.BothAttemptsConnectionCount);
        Assert.AreEqual(expected, result.BothAttemptsConnectionCount);
        Assert.AreEqual((quic.ExitCode, "tcp"), (result.ExitCode, result.ErrorMessage));
    }

    // curl's --connect-timeout inside the CONNECT reply wait ends the TCP attempt alone, so QUIC's code stands; the transfer's own
    // clock, -m or --connect-timeout in the TLS handshake, ends the transfer with 28 (measured with curl 8.24.0, BL-7627).
    [TestMethod]
    [DataRow(true, "Connection timed out after 3000 milliseconds", CurlExitCode.OperationTimedOut, DisplayName = "through a proxy, the clock")]
    [DataRow(false, "Connection timed out after 3000 milliseconds", CurlExitCode.OperationTimedOut, DisplayName = "direct, the clock")]
    [DataRow(true, "Proxy CONNECT aborted due to timeout", CurlExitCode.CouldntConnect, DisplayName = "through a proxy, the CONNECT's own limit")]
    public void AfterQuicFailed_ATimeLimitEndedTcp_KeepsItsCodeOnlyForTheTransfersClock(bool throughAProxy, string tcpMessage, CurlExitCode expected)
    {
        ConnectResult result = HttpProtocolHandler.AfterQuicFailed(
            throughAProxy ? TunnelTarget() : new ConnectTarget("example.test", 443, true),
            ConnectResult.Failed(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403"),
            ConnectResult.Failed(CurlExitCode.OperationTimedOut, tcpMessage),
            true,
            false);

        Diagnostics.Assert("exit code", expected, result.ExitCode);
        Assert.AreEqual((expected, tcpMessage), (result.ExitCode, result.ErrorMessage));
    }

    // The TCP attempt that stalls on the CONNECT has no Connected timing: its 28 is what says it reached the proxy.
    [TestMethod]
    public async Task ExecuteAsync_Http3TcpTunnelStallsUntilItsLimit_CountsBothConnections()
    {
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.OperationTimedOut, "Proxy CONNECT aborted due to timeout", new ConnectTimings(1, 2, null, null)));
        connector.MultiplexedResults.Enqueue(MultiplexedConnectResult.Failed(CurlExitCode.RecvError, "Recv failure: Connection was reset")
            .WithTcpConnectedBeforeFailure(true));

        TransferResult result = await Handler(connector).ExecuteAsync(Http3Context(
            "https://example.test/", new MemoryStream(), options: ThroughProxy(ProxyKind.Http), version: HttpVersionPreference.Http3));

        WriteResult(result);
        Assert.AreEqual((CurlExitCode.RecvError, 2), (result.ExitCode, result.Report!.ConnectionCount));
    }

    // The proxy accepts the first connection and stalls until --connect-timeout, and refuses the second: curl counts 1.
    [TestMethod]
    public void AfterQuicFailed_ProxyRefusesTheSecondConnection_CountsOne()
    {
        ConnectResult result = HttpProtocolHandler.AfterQuicFailed(
            TunnelTarget(),
            ConnectResult.Failed(CurlExitCode.OperationTimedOut, "timed out", new ConnectTimings(1, 2, null, null)),
            ConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server", new ConnectTimings(1, 2, null, null)),
            false,
            true);

        Diagnostics.Assert("both attempts' connections", 1, result.BothAttemptsConnectionCount);
        Assert.AreEqual((CurlExitCode.OperationTimedOut, 1), (result.ExitCode, result.BothAttemptsConnectionCount));
    }

    // --ssh-jump carries no QUIC and says so before opening anything, which is not why a transfer failed whose TCP attempt ran.
    [TestMethod]
    [DataRow(true, DisplayName = "through a proxy")]
    [DataRow(false, DisplayName = "direct")]
    public void AfterQuicFailed_QuicRefusedBeforeOpening_FailsAsTcpDid(bool throughAProxy)
    {
        ConnectResult tcp = ConnectResult.Failed(CurlExitCode.SslConnectError, "tcp");

        ConnectResult result = HttpProtocolHandler.AfterQuicFailed(
            throughAProxy ? TunnelTarget() : new ConnectTarget("example.test", 443, true),
            ConnectResult.RefusedBeforeOpening(CurlExitCode.NotBuiltIn, "cannot carry HTTP/3"),
            tcp,
            true,
            false);

        Diagnostics.Assert("result", tcp.ErrorMessage, result.ErrorMessage);
        Assert.AreSame(tcp, result);
    }

    private static ConnectTarget TunnelTarget() =>
        new("example.test", 443, true) { Proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 47837, null) };

    private static ConnectResult TunnelFailure(CurlExitCode exitCode, string message, ConnectTimings timings) =>
        ConnectResult.Failed(exitCode, message, timings, proxyConnectResponseCode: 200, connectReplyHeadersStored: 2, proxyConnectHeaderBytes: 52);
}
