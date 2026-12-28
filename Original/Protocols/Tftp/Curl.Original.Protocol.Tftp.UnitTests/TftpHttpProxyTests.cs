using System.Net;
using System.Text;
using Curl.Original.Protocol.Tftp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Pins <c>tftp://</c> through a proxy against curl 8.21.0's Schannel build (ADR-0056,
/// rule 4; ADR-0096), measured by BL-330, BL-345 and BL-398 against a loopback listener:
/// through an HTTP or HTTPS proxy the MASQUE <c>connect-udp</c> request goes to the proxy,
/// no datagram is sent, and the proxy's reply decides the exit 7 or 56 failure; through a
/// SOCKS proxy nothing is sent and the transfer ends with exit 97.
/// </summary>
[TestClass]
public sealed class TftpHttpProxyTests
{
    private const string BindFailed = "bind() failed; Invalid arguments";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    /// <summary>What <c>curl -sS -x http://127.0.0.1:18331 tftp://example.com/f</c> sent (BL-330).</summary>
    private static readonly byte[] ExpectedRequest = Encoding.ASCII.GetBytes(
        "GET http://127.0.0.1:18331/.well-known/masque/udp/example.com/69/ HTTP/1.1\r\n" +
        "Host: 127.0.0.1:18331\r\n" +
        "Proxy-Connection: Keep-Alive\r\n" +
        "Connection: Upgrade\r\n" +
        "Upgrade: connect-udp\r\n" +
        "Capsule-Protocol: ?1\r\n" +
        "User-Agent: curl/8.24.0\r\n" +
        "\r\n");

    [TestMethod]
    public async Task ExecuteAsync_HttpProxy_SendsMeasuredMasqueRequestToProxyAndSendsNoDatagram()
    {
        var connection = new RecordingConnection();
        var proxyConnector = new RecordingConnector(ConnectResult.Connected(connection));
        var datagramConnector = DatagramConnector();

        var result = await Execute(new TftpProtocolHandler(datagramConnector, proxyConnector), Context("tftp://example.com/f", HttpProxy()), connection);

        AssertBindFailed(result);
        Diagnostics.Diff("proxy request", ExpectedRequest, connection.Written);
        CollectionAssert.AreEqual(ExpectedRequest, connection.Written);
        Diagnostics.Assert("datagramConnector Opens count", 0, datagramConnector.Opens.Count);
        Assert.IsEmpty(datagramConnector.Opens);
        Diagnostics.Assert("connection disposed", true, connection.IsDisposed);
        Assert.IsTrue(connection.IsDisposed);
        Diagnostics.Assert("proxy connect target", new ConnectTarget("127.0.0.1", 18331, UseTls: false) { IsForwardProxy = true, ConnectFailureDestination = "example.com:69" }, proxyConnector.Targets.Single() with { Events = NoTransferEvents.Instance });
        Assert.AreEqual(new ConnectTarget("127.0.0.1", 18331, UseTls: false) { IsForwardProxy = true, ConnectFailureDestination = "example.com:69" }, proxyConnector.Targets.Single() with { Events = NoTransferEvents.Instance });
    }

    [TestMethod]
    public async Task ExecuteAsync_Http10Proxy_SendsMeasuredHttp10Request()
    {
        // Measured: curl -sS --proxy1.0 127.0.0.1:18345 tftp://example.com/f
        var connection = new RecordingConnection();

        var result = await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection))), Context("tftp://example.com/f", new ProxyEndpoint(ProxyKind.Http10, "127.0.0.1", 18345, null)), connection);

        AssertBindFailed(result);
        Assert.AreEqual(
            "GET http://127.0.0.1:18345/.well-known/masque/udp/example.com/69/ HTTP/1.0\r\n" +
            "Host: 127.0.0.1:18345\r\n" +
            "Proxy-Connection: Keep-Alive\r\n" +
            "Connection: Upgrade\r\n" +
            "Upgrade: connect-udp\r\n" +
            "Capsule-Protocol: ?1\r\n" +
            "User-Agent: curl/8.24.0\r\n" +
            "\r\n",
            Encoding.ASCII.GetString(connection.Written));
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyCredentialUserAgentAndIPv6Host_SendsMeasuredRequest()
    {
        // Measured: curl -sS -x http://127.0.0.1:18345 -U u:p -A X/1 tftp://[::1]:70/f
        var connection = new RecordingConnection();
        var proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 18345, new NetworkCredential("u", "p"));
        var context = Context("tftp://[::1]:70/f", proxy, new HttpRequestOptions { UserAgent = "X/1" });

        var result = await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection))), context, connection);

        AssertBindFailed(result);
        Assert.AreEqual(
            "GET http://127.0.0.1:18345/.well-known/masque/udp/%3A%3A1/70/ HTTP/1.1\r\n" +
            "Host: 127.0.0.1:18345\r\n" +
            "Proxy-Connection: Keep-Alive\r\n" +
            "Connection: Upgrade\r\n" +
            "Upgrade: connect-udp\r\n" +
            "Proxy-Authorization: Basic dTpw\r\n" +
            "Capsule-Protocol: ?1\r\n" +
            "User-Agent: X/1\r\n" +
            "\r\n",
            Encoding.ASCII.GetString(connection.Written));
    }

    [TestMethod]
    public async Task ExecuteAsync_EmptyUserAgent_SendsNoUserAgent()
    {
        var connection = new RecordingConnection();
        var context = Context("tftp://example.com/f", HttpProxy(), new HttpRequestOptions { UserAgent = "" });

        await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection))), context, connection);

        Diagnostics.Assert("request contains User-Agent", false, Encoding.ASCII.GetString(connection.Written).Contains("User-Agent", StringComparison.Ordinal));
        Assert.DoesNotContain("User-Agent", Encoding.ASCII.GetString(connection.Written));
    }

    [TestMethod]
    public async Task ExecuteAsync_GivenCredentialEncoding_EncodesProxyCredentialWithIt()
    {
        var connection = new RecordingConnection();
        var proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 18331, new NetworkCredential("ü", "p"));

        await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection)), Encoding.Latin1), Context("tftp://example.com/f", proxy), connection);

        Diagnostics.Assert("request has Latin-1 credential", true, Encoding.ASCII.GetString(connection.Written).Contains("Proxy-Authorization: Basic /Dpw\r\n", StringComparison.Ordinal));
        StringAssert.Contains(Encoding.ASCII.GetString(connection.Written), "Proxy-Authorization: Basic /Dpw\r\n");
    }

    [TestMethod]
    [DataRow("::1")]
    [DataRow("[::1]")]
    public async Task ExecuteAsync_IPv6Proxy_BracketsItInTheRequest(string proxyHost)
    {
        var connection = new RecordingConnection();

        await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection))), Context("tftp://example.com/f", new ProxyEndpoint(ProxyKind.Http, proxyHost, 8080, null)), connection);

        Diagnostics.Act("request text", Visible(Encoding.ASCII.GetString(connection.Written)));
        Diagnostics.Assert("request starts with bracketed IPv6 proxy", true, Encoding.ASCII.GetString(connection.Written).StartsWith("GET http://[::1]:8080/.well-known/masque/udp/example.com/69/ HTTP/1.1\r\nHost: [::1]:8080\r\n", StringComparison.Ordinal));
        StringAssert.StartsWith(
            Encoding.ASCII.GetString(connection.Written),
            "GET http://[::1]:8080/.well-known/masque/udp/example.com/69/ HTTP/1.1\r\nHost: [::1]:8080\r\n");
    }

    [TestMethod]
    public async Task ExecuteAsync_HttpProxyAndNoFileName_StillFailsWithBind()
    {
        // Measured: curl -sS -x http://127.0.0.1:18345 tftp://example.com/ sends the same
        // request and exits 7, not 71 Missing filename.
        var connection = new RecordingConnection();

        var result = await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection))), Context("tftp://example.com/", HttpProxy()), connection);

        AssertBindFailed(result);
        Diagnostics.Diff("proxy request", ExpectedRequest, connection.Written);
        CollectionAssert.AreEqual(ExpectedRequest, connection.Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_HttpProxyWithoutProxyConnector_SendsNothingAndFailsWithBind()
    {
        var datagramConnector = DatagramConnector();

        var result = await Execute(new TftpProtocolHandler(datagramConnector), Context("tftp://example.com/f", HttpProxy()));

        AssertBindFailed(result);
        Diagnostics.Assert("datagramConnector Opens count", 0, datagramConnector.Opens.Count);
        Assert.IsEmpty(datagramConnector.Opens);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyRefusesConnection_ReturnsConnectorsFailureUnchanged()
    {
        var proxyConnector = new RecordingConnector(ConnectResult.Failed(CurlExitCode.CouldntConnect, "Failed to connect to 127.0.0.1 port 18331"));
        Diagnostics.Arrange("connector result", "failed, CouldntConnect");

        var result = await Execute(new TftpProtocolHandler(DatagramConnector(), proxyConnector), Context("tftp://example.com/f", HttpProxy()));

        Diagnostics.Assert("ExitCode", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", "Failed to connect to 127.0.0.1 port 18331", result.ErrorMessage);
        Assert.AreEqual("Failed to connect to 127.0.0.1 port 18331", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoProxy_OpensTheDatagramChannelAsBefore()
    {
        var datagramConnector = DatagramConnector();
        var proxyConnector = new RecordingConnector(ConnectResult.Connected(new RecordingConnection()));

        await Execute(new TftpProtocolHandler(datagramConnector, proxyConnector), Context("tftp://example.com/f", proxy: null));

        Diagnostics.Assert("datagram opens", "example.com:69", string.Join(",", datagramConnector.Opens.Select(open => $"{open.Host}:{open.Port}")));
        CollectionAssert.AreEqual(new[] { ("example.com", 69) }, datagramConnector.Opens);
        Diagnostics.Assert("proxyConnector Targets count", 0, proxyConnector.Targets.Count);
        Assert.IsEmpty(proxyConnector.Targets);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks4, "tftp://example.com/f", true, "Send failure: Socket is not connected")]
    [DataRow(ProxyKind.Socks4a, "tftp://example.com/f", true, "Send failure: Socket is not connected")]
    [DataRow(ProxyKind.Socks5, "tftp://example.com/f", true, "Send failure: Socket is not connected")]
    [DataRow(ProxyKind.Socks5Hostname, "tftp://example.com/f", true, "Send failure: Socket is not connected")]
    [DataRow(ProxyKind.Socks5, "tftp://example.com/", true, "Send failure: Socket is not connected")]
    [DataRow(ProxyKind.Socks4, "tftp://example.com/f", false, "Send failure: Destination address required")]
    [DataRow(ProxyKind.Socks5Hostname, "tftp://example.com/f", false, "Send failure: Destination address required")]
    public async Task ExecuteAsync_SocksProxy_SendsNothingAndFailsWithSendFailure(ProxyKind kind, string url, bool isWordedAsOnWindows, string expectedMessage)
    {
        // Measured (BL-398): curl -sS --socks5 127.0.0.1:18398 tftp://example.com/f, and
        // --socks4, --socks4a, --socks5-hostname and a URL with no file name, all exit 97
        // with nothing sent to the proxy. curl 8.24.0 words it differently on Linux (BL-7546).
        var datagramConnector = DatagramConnector();
        var proxyConnector = new RecordingConnector(ConnectResult.Connected(new RecordingConnection()));

        var result = await Execute(
            new TftpProtocolHandler(datagramConnector, proxyConnector) { WordsSocksFailureAsOnWindows = isWordedAsOnWindows },
            Context(url, new ProxyEndpoint(kind, "127.0.0.1", 18398, null)));

        Diagnostics.Assert("ExitCode", CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", expectedMessage, result.ErrorMessage);
        Assert.AreEqual(expectedMessage, result.ErrorMessage);
        Diagnostics.Assert("proxyConnector Targets count", 0, proxyConnector.Targets.Count);
        Assert.IsEmpty(proxyConnector.Targets);
        // The one open resolves the proxy's name (BL-6103); none reaches the server.
        Diagnostics.Assert("datagramConnector opens", "127.0.0.1:18398", string.Join(",", datagramConnector.Opens.Select(open => $"{open.Host}:{open.Port}")));
        CollectionAssert.AreEqual(new[] { ("127.0.0.1", 18398) }, datagramConnector.Opens);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks4)]
    [DataRow(ProxyKind.Socks4a)]
    [DataRow(ProxyKind.Socks5)]
    [DataRow(ProxyKind.Socks5Hostname)]
    public async Task ExecuteAsync_SocksProxyNameDoesNotResolve_FailsWithCouldNotResolveProxy(ProxyKind kind)
    {
        // Measured (BL-6103): curl 8.22.0 -sS -x socks5://nonexistent.invalid:1 tftp://127.0.0.1:1/x,
        // the other SOCKS kinds and a URL with no file name exit 5.
        var proxyResolver = new RecordingDatagramConnector(
            DatagramOpenResult.Failed(CurlExitCode.CouldntResolveHost, "Could not resolve host: nonexistent.invalid"));
        var datagramConnector = DatagramConnector();

        var result = await Execute(
            new TftpProtocolHandler(datagramConnector, socksProxyConnector: proxyResolver),
            Context("tftp://127.0.0.1:1/", new ProxyEndpoint(kind, "nonexistent.invalid", 1, null)));

        Diagnostics.Assert("ExitCode", CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", "Could not resolve proxy: nonexistent.invalid", result.ErrorMessage);
        Assert.AreEqual("Could not resolve proxy: nonexistent.invalid", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { ("nonexistent.invalid", 1) }, proxyResolver.Opens);
        Assert.IsEmpty(datagramConnector.Opens);
    }

    [TestMethod]
    public async Task ExecuteAsync_SocksProxyNameTooLongToReport_CutsTheMessageToCurlsErrorBuffer()
    {
        // The connector cuts its "host" message to 255 characters (ADR-0072); "proxy" is one longer.
        var hostMessage = ("Could not resolve host: " + new string('a', 300))[..255];
        var proxyResolver = new RecordingDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntResolveHost, hostMessage));

        var result = await Execute(
            new TftpProtocolHandler(DatagramConnector(), socksProxyConnector: proxyResolver),
            Context("tftp://example.com/f", new ProxyEndpoint(ProxyKind.Socks5, new string('a', 300), 1080, null)));

        var expected = "Could not resolve proxy: " + new string('a', 230);
        Diagnostics.Assert("ErrorMessage", expected, result.ErrorMessage);
        Assert.AreEqual(expected, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_SocksProxyChannelFailsOtherThanResolving_ReturnsConnectorsFailureUnchanged()
    {
        const string badServers = "Could not resolve host: proxy.example (Misformatted domain name)";
        var proxyResolver = new RecordingDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.BadFunctionArgument, badServers));

        var result = await Execute(
            new TftpProtocolHandler(DatagramConnector(), socksProxyConnector: proxyResolver),
            Context("tftp://example.com/f", new ProxyEndpoint(ProxyKind.Socks5, "proxy.example", 1080, null)));

        Diagnostics.Assert("ExitCode", CurlExitCode.BadFunctionArgument, result.ExitCode);
        Assert.AreEqual(CurlExitCode.BadFunctionArgument, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", badServers, result.ErrorMessage);
        Assert.AreEqual(badServers, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_SocksProxyNameDoesNotResolve_ReportsCurlsLinesAndAProxyUsed()
    {
        // Measured (BL-6124): curl 8.22.0 -sS -v -x socks5://nonexistent.invalid:1 tftp://127.0.0.1:1/x.
        var proxyResolver = new RecordingDatagramConnector(
            DatagramOpenResult.Failed(CurlExitCode.CouldntResolveHost, "Could not resolve host: nonexistent.invalid").WithConnectionNumber(3));
        var events = new RecordingTransferEvents();

        var result = await Execute(
            new TftpProtocolHandler(DatagramConnector(), socksProxyConnector: proxyResolver),
            Context("tftp://127.0.0.1:1/x", new ProxyEndpoint(ProxyKind.Socks5, "nonexistent.invalid", 1, null), events: events));

        CollectionAssert.AreEqual(
            new[]
            {
                "Could not resolve proxy: nonexistent.invalid",
                "Could not resolve proxy: nonexistent.invalid",
                "Could not resolve: nonexistent.invalid:1",
                "closing connection #3",
            },
            events.Steps);
        Assert.IsTrue(result.Report?.UsedProxy);
        Assert.IsNull(result.Report?.Timings);
    }

    [TestMethod]
    public async Task ExecuteAsync_SocksProxyResolves_ReportsCurlsLinesAProxyUsedAndTimes()
    {
        // Measured (BL-6124): curl 8.22.0 -sS -v -x socks5://127.0.0.1:1 tftp://127.0.0.1:1/x.
        var proxyResolver = new RecordingDatagramConnector(
            DatagramOpenResult.Opened(new ScriptedDatagramChannel(new IPEndPoint(IPAddress.Loopback, 1), [])).WithConnectionNumber(2));
        var events = new RecordingTransferEvents();

        var result = await Execute(
            new TftpProtocolHandler(DatagramConnector(), socksProxyConnector: proxyResolver) { WordsSocksFailureAsOnWindows = true },
            Context("tftp://127.0.0.1:1/x", new ProxyEndpoint(ProxyKind.Socks5, "127.0.0.1", 1, null), events: events));

        CollectionAssert.AreEqual(
            new[]
            {
                "  Trying 127.0.0.1:1...",
                "Send failure: Socket is not connected",
                "Failed to send SOCKS request: Failed sending data to the peer",
                "closing connection #2",
            },
            events.Steps);
        Assert.IsTrue(result.Report?.UsedProxy);
        var timings = result.Report?.Timings;
        Assert.IsNotNull(timings);
        Assert.IsNotNull(timings.Connect?.NameResolved);
        Assert.IsNull(timings.Connect.Connected);
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.AreEqual(timings.Completed, timings.RequestSent);
        Assert.AreEqual(timings.Completed, timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task ExecuteAsync_SocksProxyResolves_ReportsTheProxysResolveBeforeTheTryingLine()
    {
        // Measured (BL-6136): curl 8.22.0 -sS -v -x socks5h://localhost:1 tftp://127.0.0.1:1/x writes
        // "Host localhost:1 was resolved." and the address lines before "  Trying [::1]:1...".
        var proxyResolver = new RecordingDatagramConnector(
            DatagramOpenResult.Opened(new ScriptedDatagramChannel(new IPEndPoint(IPAddress.IPv6Loopback, 1), [])));
        var events = new RecordingTransferEvents();
        var handler = new TftpProtocolHandler(DatagramConnector(), socksProxyConnector: proxyResolver)
        {
            ReportSocksProxyResolve = (host, port, transferEvents, _) =>
            {
                transferEvents.ReportInfo($"resolve {host}:{port}");
                return ValueTask.CompletedTask;
            },
        };

        await Execute(handler, Context("tftp://127.0.0.1:1/x", new ProxyEndpoint(ProxyKind.Socks5Hostname, "localhost", 1, null), events: events));

        CollectionAssert.AreEqual(new[] { "resolve localhost:1", "  Trying [::1]:1..." }, events.Steps.Take(2).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_HttpsProxy_SendsMeasuredMasqueRequestOverTls()
    {
        // Measured (BL-398): curl -sS --proxy-insecure -x https://127.0.0.1:18398 tftp://example.com/f
        // against a TLS loopback proxy answering 200.
        var connection = new RecordingConnection();
        var proxyConnector = new RecordingConnector(ConnectResult.Connected(connection));
        var datagramConnector = DatagramConnector();

        var result = await Execute(new TftpProtocolHandler(datagramConnector, proxyConnector), Context("tftp://example.com/f", new ProxyEndpoint(ProxyKind.Https, "127.0.0.1", 18398, null)), connection);

        AssertBindFailed(result);
        Assert.AreEqual(
            "GET https://127.0.0.1:18398/.well-known/masque/udp/example.com/69/ HTTP/1.1\r\n" +
            "Host: 127.0.0.1:18398\r\n" +
            "Proxy-Connection: Keep-Alive\r\n" +
            "Connection: Upgrade\r\n" +
            "Upgrade: connect-udp\r\n" +
            "Capsule-Protocol: ?1\r\n" +
            "User-Agent: curl/8.24.0\r\n" +
            "\r\n",
            Encoding.ASCII.GetString(connection.Written));
        Diagnostics.Assert("proxy connect target", new ConnectTarget("127.0.0.1", 18398, UseTls: true) { IsForwardProxy = true, ConnectFailureDestination = "example.com:69" }, proxyConnector.Targets.Single() with { Events = NoTransferEvents.Instance });
        Assert.AreEqual(new ConnectTarget("127.0.0.1", 18398, UseTls: true) { IsForwardProxy = true, ConnectFailureDestination = "example.com:69" }, proxyConnector.Targets.Single() with { Events = NoTransferEvents.Instance });
        Diagnostics.Assert("datagramConnector Opens count", 0, datagramConnector.Opens.Count);
        Assert.IsEmpty(datagramConnector.Opens);
    }

    [TestMethod]
    public async Task ExecuteAsync_HttpsProxyHandshakeFails_ReturnsConnectorsFailureUnchanged()
    {
        // Measured (BL-398): a proxy that never answers the TLS handshake is exit 35.
        const string handshakeFailed = "schannel: failed to receive handshake, SSL/TLS connection failed";
        var proxyConnector = new RecordingConnector(ConnectResult.Failed(CurlExitCode.SslConnectError, handshakeFailed));
        Diagnostics.Arrange("connector result", "failed, SslConnectError: " + handshakeFailed);

        var result = await Execute(new TftpProtocolHandler(DatagramConnector(), proxyConnector), Context("tftp://example.com/f", new ProxyEndpoint(ProxyKind.Https, "127.0.0.1", 18398, null)));

        Diagnostics.Assert("ExitCode", CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", handshakeFailed, result.ErrorMessage);
        Assert.AreEqual(handshakeFailed, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Https)]
    public async Task ExecuteAsync_ProxyAnswers403_FailsWithTunnelFailedResponse403(ProxyKind kind)
    {
        // Measured (BL-398) through both an HTTP and an HTTPS proxy.
        var connection = new RecordingConnection("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n");
        Diagnostics.Arrange("proxy reply", "403 Forbidden");

        var result = await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection))), Context("tftp://example.com/f", new ProxyEndpoint(kind, "127.0.0.1", 18398, null)), connection);

        Diagnostics.Assert("ExitCode", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", "CONNECT-UDP tunnel failed, response 403", result.ErrorMessage);
        Assert.AreEqual("CONNECT-UDP tunnel failed, response 403", result.ErrorMessage);
        Diagnostics.Assert("connection disposed", true, connection.IsDisposed);
        Assert.IsTrue(connection.IsDisposed);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: connect-udp\r\nCapsule-Protocol: ?1\r\n\r\n", BindFailed)]
    [DataRow("HTTP/1.1 204 No\r\n\r\n", BindFailed)]
    [DataRow("HTTP/1.1 200 OK\n\n", BindFailed)]
    [DataRow("HTTP/1.1 302 Found\r\nContent-Length: 0\r\n\r\n", "CONNECT-UDP tunnel failed, response 302")]
    [DataRow("HTTP/1.1 407 Proxy Auth\r\nContent-Length: 0\r\n\r\n", "CONNECT-UDP tunnel failed, response 407")]
    [DataRow("garbage\r\n\r\n", "CONNECT-UDP tunnel failed, response 0")]
    [DataRow("HTTP/1.1 2000 OK\r\n\r\n", "CONNECT-UDP tunnel failed, response 0")]
    [DataRow("HTTP/1.1 2x0 OK\r\n\r\n", "CONNECT-UDP tunnel failed, response 0")]
    [DataRow("HTTP/1.1\r\n\r\n", "CONNECT-UDP tunnel failed, response 0")]
    [DataRow("\r\n", "CONNECT-UDP tunnel failed, response 0")]
    public async Task ExecuteAsync_ProxyReply_FailsAsMeasured(string reply, string expectedMessage)
    {
        // Measured (BL-398) for 101, 204, 302, 407 and "garbage"; a 101 or 2xx accepts the
        // tunnel, anything else refuses it, and a first line that is not a status line is 0.
        var connection = new RecordingConnection(reply + "unread");
        Diagnostics.Arrange("proxy reply", Visible(reply));
        Diagnostics.Arrange("proxy reply length", reply.Length);
        Diagnostics.Arrange("expected message", expectedMessage);

        var result = await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection))), Context("tftp://example.com/f", HttpProxy()), connection);

        Diagnostics.Assert("ExitCode", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", expectedMessage, result.ErrorMessage);
        Assert.AreEqual(expectedMessage, result.ErrorMessage);
        Diagnostics.Assert("reply bytes read", reply.Length, connection.ReplyBytesRead);
        Assert.AreEqual(reply.Length, connection.ReplyBytesRead);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyClosesMidReply_FailsWithProxyConnectAborted()
    {
        var connection = new RecordingConnection("HTTP/1.1 200 OK\r\nX: y\r\n");
        Diagnostics.Arrange("proxy reply", "200 status line and one header, cut off before the blank line");

        var result = await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection))), Context("tftp://example.com/f", HttpProxy()), connection);

        Diagnostics.Assert("ExitCode", CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", "Proxy CONNECT aborted", result.ErrorMessage);
        Assert.AreEqual("Proxy CONNECT aborted", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyClosesWithoutReply_FailsWithProxyConnectAborted()
    {
        // Measured (BL-398): curl -sS -x http://127.0.0.1:18398 tftp://example.com/f against
        // a proxy that closes without replying.
        var connection = new RecordingConnection("");
        Diagnostics.Arrange("proxy reply", "(none, closes at once)");

        var result = await Execute(new TftpProtocolHandler(DatagramConnector(), new RecordingConnector(ConnectResult.Connected(connection))), Context("tftp://example.com/f", HttpProxy()), connection);

        Diagnostics.Assert("ExitCode", CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", "Proxy CONNECT aborted", result.ErrorMessage);
        Assert.AreEqual("Proxy CONNECT aborted", result.ErrorMessage);
    }

    private void AssertBindFailed(TransferResult result)
    {
        Diagnostics.Assert("ExitCode", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Diagnostics.Assert("ErrorMessage", BindFailed, result.ErrorMessage);
        Assert.AreEqual(BindFailed, result.ErrorMessage);
    }

    private static string Visible(string text) =>
        text.Replace("\r", "\\r", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);

    private static ProxyEndpoint HttpProxy() => new(ProxyKind.Http, "127.0.0.1", 18331, null);

    // A datagram connector whose channel answers with one short DATA block, so a transfer
    // that reaches it ends at once.
    private static RecordingDatagramConnector DatagramConnector() =>
        new(DatagramOpenResult.Opened(new ScriptedDatagramChannel(
            new IPEndPoint(IPAddress.Loopback, 69),
            [([0, 3, 0, 1, (byte)'x'], new IPEndPoint(IPAddress.Loopback, 50123))])));

    private TransferContext Context(string url, ProxyEndpoint? proxy, HttpRequestOptions? http = null, ITransferEvents? events = null)
    {
        Diagnostics.Arrange("url", url);
        Diagnostics.Arrange("proxy", proxy is null ? "(none)" : $"{proxy.Kind} {proxy.Host}:{proxy.Port}, credential user {proxy.Credential?.UserName ?? "(none)"}");
        Diagnostics.Arrange("user agent option", http is null ? "(default)" : http.UserAgent is null ? "(default)" : $"\"{http.UserAgent}\"");
        return new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Proxy = proxy, Http = http, Events = events ?? new RecordingTransferEvents() };
    }

    private async Task<TransferResult> Execute(TftpProtocolHandler handler, TransferContext context, RecordingConnection? connection = null)
    {
        TransferResult result;
        using (Diagnostics.Phase("execute"))
        {
            result = await handler.ExecuteAsync(context);
        }

        TftpTestDiagnostics.Result(Diagnostics, result);
        if (connection is not null)
        {
            Diagnostics.Bytes("written to proxy connection", connection.Written);
            Diagnostics.Act("reply bytes read", connection.ReplyBytesRead);
            Diagnostics.Act("connection disposed", connection.IsDisposed);
        }

        return result;
    }
}
