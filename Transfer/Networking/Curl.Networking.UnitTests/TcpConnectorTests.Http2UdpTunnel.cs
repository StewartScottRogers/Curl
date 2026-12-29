using Curl.Http2;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins STD-567 (BL-7049): under <c>--proxy-http2</c> an <c>h2</c> proxy gets CONNECT-UDP as an extended CONNECT
/// with <c>:protocol connect-udp</c>, with curl 8.24.0's <c>-v</c> lines (measured 2026-12-27).
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    public async Task OpenUdpTunnelAsync_ThroughAnH2Proxy_SendsAnExtendedConnectAndOpensOnTwoHundred()
    {
        var proxyTls = new ScriptedConnection(ProxyFrames(StatusHeaders(1, "200")));
        var events = new RecordingTransferEvents();

        var result = await OpenHttp2UdpTunnelAsync(proxyTls, events);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsNotNull(result.Channel);
        Assert.Contains("CONNECT-UDP: 'h2' negotiated", events.Info);
        Assert.Contains("Establishing HTTP/2 proxy UDP tunnel to example.test:443", events.Info);
        Assert.Contains("Response Headers (0 total):", events.Info);
        Assert.Contains("CONNECT-UDP tunnel established, response 200 but no capsule-protocol header found", events.Info);
        Assert.Contains("CONNECT-UDP phase completed for HTTP/2 proxy", events.Info);
        var headers = (await ReadClientFramesAsync(proxyTls.Written)).Single(frame => frame.Type == Http2FrameType.Headers);
        CollectionAssert.AreEqual(
            new[]
            {
                ":method: CONNECT",
                ":scheme: https",
                ":authority: localhost:18405",
                ":path: /.well-known/masque/udp/example.test/443/",
                ":protocol: connect-udp",
                "capsule-protocol: ?1",
            },
            new HpackDecoder().Decode(Http2FramePayloadParser.ParseHeaders(headers).Fragment.Span).Select(field => $"{field.Name}: {field.Value}").ToArray());
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenAnH2ProxyNamesTheCapsuleProtocol_ReportsEstablishedAlone()
    {
        var reply = Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([new HeaderField(":status", "200"), new HeaderField("capsule-protocol", "?1")]), isEndStream: false, isEndHeaders: true);
        var events = new RecordingTransferEvents();

        await OpenHttp2UdpTunnelAsync(new ScriptedConnection(ProxyFrames(reply)), events);

        Assert.Contains("Response Headers (1 total):", events.Info);
        Assert.Contains("  capsule-protocol: ?1", events.Info);
        Assert.Contains("CONNECT-UDP tunnel established, response 200", events.Info);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenAnH2ProxyRefuses_FailsWithExit7AndCurlsWords()
    {
        var proxyTls = new ScriptedConnection(ProxyFrames(StatusHeaders(1, "501", isEndStream: true)));
        var events = new RecordingTransferEvents();

        var result = await OpenHttp2UdpTunnelAsync(proxyTls, events);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to establish CONNECT-UDP tunnel, response 501", result.ErrorMessage);
        Assert.Contains("CONNECT-UDP Response Status 501", events.Info);
        Assert.IsTrue(proxyTls.IsDisposed);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenAnH2ProxyResetsTheStream_FailsWithExit56()
    {
        var proxyTls = new ScriptedConnection(ProxyFrames(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.RefusedStream)));

        var result = await OpenHttp2UdpTunnelAsync(proxyTls, new RecordingTransferEvents());

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.IsTrue(proxyTls.IsDisposed);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheConnectToAnH2ProxyIsCancelled_DisposesItsConnectionAndRethrows()
    {
        var proxyTls = new ScriptedConnection(ProxyFrames()) { ExceptionAfterScript = new OperationCanceledException() };

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await OpenHttp2UdpTunnelAsync(proxyTls, new RecordingTransferEvents()));

        Assert.IsTrue(proxyTls.IsDisposed);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenAnH2ProxyStaysSilentUntilTheConnectTimeout_FailsWithTheConnectsWords()
    {
        // curl --proxy-http2 --connect-timeout 3: curl: (28) Proxy CONNECT aborted due to timeout (BL-7598)
        var time = new ManualTimeProvider();
        var proxyTls = new CapsuleQuicProxyConnection(string.Empty, null) { StaysSilent = true };
        var connector = new TcpConnector(
            new FakeDnsResolver(ProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection([]) },
            new AlpnRecordingTlsProvider(proxyTls, "h2"),
            time,
            HttpProxyTunnelOptions.Default with { ProxyHttp2 = true },
            connectTimeout: TimeSpan.FromSeconds(3));

        var opening = connector.OpenUdpTunnelAsync(new ConnectTarget("example.test", 443, UseTls: false) { Proxy = HttpsProxy }, CancellationToken.None).AsTask();
        await proxyTls.Waiting.Task;
        time.Advance(3000);
        var result = await opening;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Proxy CONNECT aborted due to timeout", result.ErrorMessage);
        Assert.IsTrue(proxyTls.IsDisposed);
    }

    [TestMethod]
    public void ConnectUdpHeaderFields_WithProxyAuthorization_SendsItLast()
    {
        var fields = Http2ProxyTunnelConnection.ConnectUdpHeaderFields("::1", 443, HttpsProxy, "Basic dTpw");

        Assert.AreEqual("proxy-authorization: Basic dTpw", $"{fields[^1].Name}: {fields[^1].Value}");
        Assert.AreEqual("/.well-known/masque/udp/%3A%3A1/443/", fields[3].Value);
    }

    private static async Task<DatagramOpenResult> OpenHttp2UdpTunnelAsync(ScriptedConnection proxyTls, RecordingTransferEvents events)
    {
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(proxyTls, "h2"), proxyHttp2: true);
        return await connector.OpenUdpTunnelAsync(new ConnectTarget("example.test", 443, UseTls: false) { Events = events, Proxy = HttpsProxy }, CancellationToken.None);
    }
}
