using System.Net;
using System.Text;

using Curl.Http2;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Drives <see cref="TcpConnector" /> through an HTTPS proxy under <c>--proxy-http2</c>
/// (ADR-0408): the proxy is offered <c>h2,http/1.1</c>, an <c>h2</c> proxy is tunnelled through
/// an HTTP/2 <c>CONNECT</c> stream, and an <c>http/1.1</c> one through the HTTP/1.1 CONNECT.
/// The <c>-v</c> lines are curl 8.18.0's (OpenSSL, nghttp2), measured in BL-1413's Notes with
/// <c>curl -v --proxy-insecure --proxy-http2 -p -x https://172.26.96.1:18443 http://example.test/</c>.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private static string[] Http2TunnelPrefaceLines =>
        [.. ProxyResolvedAndTriedLines, "CONNECT: 'h2' negotiated", "Establishing HTTP/2 proxy tunnel to example.test:443"];

    [TestMethod]
    public async Task ConnectAsync_ThroughAnHttpsProxyWithoutProxyHttp2_OffersHttp11Alone()
    {
        var tlsProvider = new AlpnRecordingTlsProvider(new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply)), "http/1.1");
        var connector = CreateHttp2ProxyConnector(tlsProvider, proxyHttp2: false);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Proxy = HttpsProxy });

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "http/1.1" }, tlsProvider.ReceivedApplicationProtocols.ToArray());
    }

    [TestMethod]
    public async Task ConnectAsync_WhenAnH2ProxyAnswers200_SendsAConnectStreamAndCarriesTheTargetsBytesInItsDataFrames()
    {
        var proxyTls = new ScriptedConnection(ProxyFrames(StatusHeaders(1, "200"), Http2FrameFactory.CreateData(1, "hello"u8.ToArray(), isEndStream: false)));
        var tlsProvider = new AlpnRecordingTlsProvider(proxyTls, "h2");
        var events = new RecordingTransferEvents();
        var connector = CreateHttp2ProxyConnector(tlsProvider, proxyHttp2: true);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Events = events, Proxy = HttpsProxy });

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "h2", "http/1.1" }, tlsProvider.ReceivedApplicationProtocols.ToArray());
        CollectionAssert.AreEqual(
            Http2TunnelPrefaceLines.Concat(["CONNECT Response Status 200", "Response Headers (0 total):", "CONNECT tunnel established, response 200", "CONNECT phase completed for HTTP/2 proxy"]).ToArray(),
            events.Info);
        var sentFrames = await ReadClientFramesAsync(proxyTls.Written);
        var headers = sentFrames.Single(frame => frame.Type == Http2FrameType.Headers);
        Assert.AreEqual(1, headers.StreamId);
        Assert.IsFalse(headers.HasFlag(Http2FrameFlags.EndStream));
        CollectionAssert.AreEqual(
            new[] { ":method: CONNECT", ":authority: example.test:443", "user-agent: curl/8.24.0" },
            new HpackDecoder().Decode(Http2FramePayloadParser.ParseHeaders(headers).Fragment.Span).Select(field => $"{field.Name}: {field.Value}").ToArray());

        var connection = result.Connection!;
        var buffer = new byte[16];
        var read = await connection.ReadAsync(buffer, CancellationToken.None);
        Assert.AreEqual("hello", Encoding.Latin1.GetString(buffer, 0, read));
        var writtenBefore = proxyTls.Written.Count;
        await connection.WriteAsync("ping"u8.ToArray(), CancellationToken.None);
        var data = (await ReadFramesAsync(proxyTls.Written.Skip(writtenBefore).ToArray())).Single();
        Assert.AreEqual(Http2FrameType.Data, data.Type);
        Assert.AreEqual(1, data.StreamId);
        Assert.AreEqual("ping", Encoding.Latin1.GetString(data.Payload.Span));
    }

    [TestMethod]
    [DataRow("407", DisplayName = "407")]
    [DataRow("403", DisplayName = "403")]
    public async Task ConnectAsync_WhenAnH2ProxyRefusesTheConnect_FailsWithExit7AfterTheRepliesStatusAndFields(string status)
    {
        // curl 8.24.0 writes the status and each field, then "curl: (7) Could not connect to server" (measured, BL-7073).
        var reply = new HpackEncoder().Encode([new HeaderField(":status", status), new HeaderField("content-length", "0")]);
        var proxyTls = new ScriptedConnection(ProxyFrames(Http2FrameFactory.CreateHeaders(1, reply, isEndStream: true, isEndHeaders: true)));
        var events = new RecordingTransferEvents();
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(proxyTls, "h2"), proxyHttp2: true);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Events = events, Proxy = HttpsProxy });

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Could not connect to server", result.ErrorMessage);
        Assert.IsNull(result.Connection);
        Assert.IsTrue(proxyTls.IsDisposed);
        CollectionAssert.AreEqual(
            Http2TunnelPrefaceLines.Concat([$"CONNECT Response Status {status}", "Response Headers (1 total):", "  content-length: 0"]).ToArray(),
            events.Info);
    }

    [TestMethod]
    [DataRow("407", "Basic realm=\"r\"", true, DisplayName = "407 offering the scheme sent")]
    [DataRow("407", "Digest realm=\"r\", nonce=\"n1\"", false, DisplayName = "407 offering another scheme")]
    [DataRow("403", "Basic realm=\"r\"", false, DisplayName = "403")]
    public async Task ConnectAsync_WhenAnH2ProxyRefusesBasicCredentials_WritesCurlsAuthenticationLines(string status, string challenge, bool refused)
    {
        // curl 8.24.0 on Linux, -U a:b against an h2 proxy (measured, BL-7543 Notes).
        var reply = new HpackEncoder().Encode([new HeaderField(":status", status), new HeaderField("proxy-authenticate", challenge)]);
        var proxyTls = new ScriptedConnection(ProxyFrames(Http2FrameFactory.CreateHeaders(1, reply, isEndStream: true, isEndHeaders: true)));
        var events = new RecordingTransferEvents();
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(proxyTls, "h2"), proxyHttp2: true);
        var proxy = HttpsProxy with { Credential = new NetworkCredential("a", "b") };

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Events = events, Proxy = proxy });

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        string[] expected =
        [
            .. Http2TunnelPrefaceLines[..^1], "Proxy auth using Basic with user 'a'", Http2TunnelPrefaceLines[^1],
            $"CONNECT Response Status {status}", "Response Headers (1 total):", $"  proxy-authenticate: {challenge}",
            .. refused ? ["Basic authentication problem, ignoring."] : Array.Empty<string>(),
        ];
        CollectionAssert.AreEqual(expected, events.Info);
    }

    [TestMethod]
    [DataRow(1, 0u, DisplayName = "covering the CONNECT stream")]
    [DataRow(0, 2u, DisplayName = "refusing the CONNECT stream")]
    public async Task ConnectAsync_WhenAnH2ProxySendsGoAway_WritesCurlsLineForIt(int lastStreamId, uint errorCode)
    {
        var frames = ProxyFrames(Http2FrameFactory.CreateGoAway(lastStreamId, (Http2ErrorCode)errorCode, default), StatusHeaders(1, "200"));
        var events = new RecordingTransferEvents();
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(new ScriptedConnection(frames), "h2"), proxyHttp2: true);

        await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Events = events, Proxy = HttpsProxy });

        Assert.AreEqual($"received GOAWAY, error={errorCode}, last_stream={lastStreamId}", events.Info[Http2TunnelPrefaceLines.Length]);
    }

    [TestMethod]
    [DataRow(true, false, "OpenSSL SSL_read: SSL_ERROR_SYSCALL, errno 0", DisplayName = "TLS target off Windows")]
    [DataRow(true, true, null, DisplayName = "TLS target on Windows")]
    [DataRow(false, false, null, DisplayName = "plain target")]
    public void ProxyClosedMessageUnder_TargetsTlsAndPlatform_IsOpenSslsTextOnlyForTlsOffWindows(bool targetUsesTls, bool isWindows, string? expected) =>
        Assert.AreEqual(expected, TcpConnector.ProxyClosedMessageUnder(targetUsesTls, isWindows));

    [TestMethod]
    public async Task ConnectAsync_WhenAnH2ProxyResetsTheConnectStream_FailsWithExit56OverAnOpenedTcpConnection()
    {
        // curl 8.24.0 prints "curl: (56) Failure when receiving data from the peer", with %{num_connects} 1 (measured, STD-523).
        var proxyTls = new ScriptedConnection(ProxyFrames(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.RefusedStream)));
        var events = new RecordingTransferEvents();
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(proxyTls, "h2"), proxyHttp2: true);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Events = events, Proxy = HttpsProxy });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Failure when receiving data from the peer", result.ErrorMessage);
        Assert.IsTrue(result.IsTcpConnectedBeforeFailure);
        Assert.IsTrue(proxyTls.IsDisposed);
        CollectionAssert.AreEqual(Http2TunnelPrefaceLines, events.Info);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenAnH2ProxyAnswersWithoutAStatus_FailsWithExit56AndCurlsMessageAsAVerboseLine()
    {
        const string message = "process_pending_input: nghttp2_session_mem_recv() returned -902:The user callback function failed";
        var headers = Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([new HeaderField("x-note", "b")]), isEndStream: false, isEndHeaders: true);
        var events = new RecordingTransferEvents();
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(new ScriptedConnection(ProxyFrames(headers)), "h2"), proxyHttp2: true);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Events = events, Proxy = HttpsProxy });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        CollectionAssert.AreEqual(Http2TunnelPrefaceLines.Append(message).ToArray(), events.Info);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenTheConnectToAnH2ProxyIsCancelled_DisposesItsConnectionAndRethrows()
    {
        var proxyTls = new ScriptedConnection(ProxyFrames()) { ExceptionAfterScript = new OperationCanceledException() };
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(proxyTls, "h2"), proxyHttp2: true);

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Proxy = HttpsProxy }));

        Assert.IsTrue(proxyTls.IsDisposed);
    }

    [TestMethod]
    [DataRow(1, DisplayName = "part way through the reply")]
    [DataRow(int.MaxValue, DisplayName = "before the reply")]
    public async Task ConnectAsync_WhenAnH2ProxyClosesItsConnectionBeforeAWholeReply_FailsWithExit7(int missingBytes)
    {
        var reply = ProxyFrames(StatusHeaders(1, "200"));
        var proxyTls = new ScriptedConnection(missingBytes == 1 ? reply[..^1] : ProxyFrames());
        var connector = CreateHttp2ProxyConnector(new AlpnRecordingTlsProvider(proxyTls, "h2"), proxyHttp2: true);

        var events = new RecordingTransferEvents();
        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: false) { Events = events, Proxy = HttpsProxy });

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("proxy closed connection", events.Info[^1]);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("proxy closed connection", result.ErrorMessage);
        Assert.IsTrue(proxyTls.IsDisposed);
    }

    [TestMethod]
    public async Task ConnectAsync_WhenTheProxyPicksHttp11UnderProxyHttp2_FallsBackToTheHttp11Connect()
    {
        var proxyTls = new ScriptedConnection(Encoding.Latin1.GetBytes(EstablishedReply));
        var tlsProvider = new AlpnRecordingTlsProvider(proxyTls, "http/1.1");
        var events = new RecordingTransferEvents();
        var connector = CreateHttp2ProxyConnector(tlsProvider, proxyHttp2: true);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 80, UseTls: false) { Events = events, Proxy = HttpsProxy });

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "h2", "http/1.1" }, tlsProvider.ReceivedApplicationProtocols.ToArray());
        CollectionAssert.AreEqual(
            ProxyResolvedAndTriedLines
                .Concat(["CONNECT: 'http/1.1' negotiated", "Establishing HTTP proxy tunnel to example.test:80"])
                .Concat(["CONNECT phase completed for HTTP proxy", "CONNECT tunnel established, response 200"])
                .ToArray(),
            events.Info);
        StringAssert.StartsWith(Encoding.Latin1.GetString(proxyTls.Written.ToArray()), "CONNECT example.test:80 HTTP/1.1\r\n");
    }

    /// <summary>Builds the bytes an h2 proxy sends: its empty SETTINGS, then <paramref name="frames" />.</summary>
    internal static byte[] ProxyFrames(params Http2Frame[] frames) =>
        [.. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])), .. frames.SelectMany(Http2FrameCodec.Serialize)];

    /// <summary>Builds a HEADERS frame on <paramref name="streamId" /> holding <c>:status</c> <paramref name="status" />.</summary>
    internal static Http2Frame StatusHeaders(int streamId, string status, bool isEndStream = false) =>
        Http2FrameFactory.CreateHeaders(streamId, new HpackEncoder().Encode([new HeaderField(":status", status)]), isEndStream, isEndHeaders: true);

    /// <summary>Reads the frames a client wrote after its connection preface.</summary>
    internal static Task<List<Http2Frame>> ReadClientFramesAsync(List<byte> written) =>
        ReadFramesAsync(written.Skip(Http2Connection.ClientPreface.Length).ToArray());

    [TestMethod]
    public async Task ConnectAsync_ThroughAnH2TunnelToAnHttpsOriginWithoutSetupTracing_WritesNoSslFilterAddedLine()
    {
        // Without --trace-config setup the h2 tunnel's TLS to the origin adds no SSL-filter line (AF-0454).
        var proxyTls = new ScriptedConnection(ProxyFrames(StatusHeaders(1, "200")));
        var tlsProvider = new AlpnRecordingTlsProvider(proxyTls, "h2");
        var events = new RecordingTransferEvents();
        var connector = CreateHttp2ProxyConnector(tlsProvider, proxyHttp2: true);

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("example.test", 443, UseTls: true) { Events = events, Proxy = HttpsProxy, PoolScheme = "https" });

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.Contains("CONNECT phase completed for HTTP/2 proxy", events.Info);
        Assert.DoesNotContain(TcpConnector.SslFilterAddedLine, events.Info);
    }

    private static async Task<List<Http2Frame>> ReadFramesAsync(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        List<Http2Frame> frames = [];
        while (await Http2FrameCodec.ReadAsync(stream, 1 << 24, CancellationToken.None) is { } frame)
        {
            frames.Add(frame);
        }

        return frames;
    }

    private static TcpConnector CreateHttp2ProxyConnector(AlpnRecordingTlsProvider tlsProvider, bool proxyHttp2) =>
        new(
            new FakeDnsResolver(ProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection([]) },
            tlsProvider,
            new ManualTimeProvider(),
            HttpProxyTunnelOptions.Default with { ProxyHttp2 = proxyHttp2 });

    /// <summary>A TLS provider whose one handshake returns <paramref name="secured" /> agreeing on <paramref name="agreedProtocol" />, recording the offer.</summary>
    private sealed class AlpnRecordingTlsProvider(IConnection secured, string agreedProtocol) : IHandshakeReportingTlsProvider
    {
        public List<string> ReceivedApplicationProtocols { get; } = [];

        public TlsClientRoute Route => TlsClientRoute.SslStream;

        public string? RouteReason => null;

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(
            IConnection plaintext,
            string targetHost,
            ITransferEvents events,
            bool isProxy,
            IReadOnlyList<string> applicationProtocols,
            CancellationToken cancellationToken)
        {
            ReceivedApplicationProtocols.AddRange(applicationProtocols);
            return AuthenticateAsClientAsync(plaintext, targetHost, cancellationToken);
        }

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(secured, null, applicationProtocol: agreedProtocol));
    }
}
