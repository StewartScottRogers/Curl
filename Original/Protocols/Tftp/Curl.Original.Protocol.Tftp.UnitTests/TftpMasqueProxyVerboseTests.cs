using System.Net;
using System.Text;
using Curl.Original.Protocol.Tftp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Pins the <c>-v</c> lines of <c>tftp://</c> through an HTTP proxy against curl 8.22.0's
/// (Schannel, measured through a recording proxy, BL-6223): the CONNECT-UDP request and the reply
/// lines, the lines after a reply that opens the tunnel, <c>closing connection #N</c>, and the
/// connect target that names the TFTP server in the connector's failure.
/// </summary>
[TestClass]
public sealed class TftpMasqueProxyVerboseTests
{
    private const string RequestHeadBegin = "GET http://127.0.0.1:45098/.well-known/masque/udp/127.0.0.1/45069/ HTTP/1.1\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_ProxyAnswers403_ReportsRequestReplyFailureAndClosing()
    {
        var events = new HeadRecordingEvents();

        var (result, _) = await Execute("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n", events);

        Assert.AreEqual("CONNECT-UDP tunnel failed, response 403", result.ErrorMessage);
        string[] expected =
        [
            "CONNECT-UDP: no ALPN negotiated",
            "Establishing HTTP proxy UDP tunnel to 127.0.0.1:45069",
            "> " + RequestHeadBegin,
            "< HTTP/1.1 403 Forbidden\r\n",
            "< Content-Length: 0\r\n",
            "< \r\n",
            "CONNECT-UDP tunnel failed, response 403",
            "closing connection #7",
        ];
        Diagnostics.Assert("steps", string.Join("|", expected), string.Join("|", events.Steps));
        CollectionAssert.AreEqual(expected, events.Steps.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyAnswers200_ReportsTunnelEstablishedAndTheStateAfterIt()
    {
        var events = new HeadRecordingEvents();

        var (result, _) = await Execute("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nTransfer-Encoding: chunked\r\nX-Other: 1\r\n\r\n", events);

        Assert.AreEqual("bind() failed; Invalid arguments", result.ErrorMessage);
        string[] expected =
        [
            "CONNECT-UDP: no ALPN negotiated",
            "Establishing HTTP proxy UDP tunnel to 127.0.0.1:45069",
            "> " + RequestHeadBegin,
            "< HTTP/1.1 200 OK\r\n",
            "< Content-Length: 0\r\n",
            "Ignoring Content-Length in CONNECT-UDP 200 response",
            "< Transfer-Encoding: chunked\r\n",
            "Ignoring Transfer-Encoding in CONNECT-UDP 200 response",
            "< X-Other: 1\r\n",
            "< \r\n",
            "CONNECT-UDP phase completed for HTTP proxy",
            "CONNECT-UDP tunnel established, response 200",
            "Established connection to 127.0.0.1 (127.0.0.1 port 45098) from  port 0 ",
            "set timeouts for state 0; Total 300000, retry 6 maxtry 50",
            "bind() failed; Invalid arguments",
            "closing connection #7",
        ];
        Diagnostics.Assert("steps", string.Join("|", expected), string.Join("|", events.Steps));
        CollectionAssert.AreEqual(expected, events.Steps.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyAnswers101_ReportsTunnelEstablishedWithNoIgnoredLine()
    {
        var events = new HeadRecordingEvents();

        await Execute("HTTP/1.1 101 Switching Protocols\r\nUpgrade: connect-udp\r\n\r\n", events);

        Assert.IsFalse(events.Steps.Any(step => step.StartsWith("Ignoring", StringComparison.Ordinal)));
        CollectionAssert.Contains(events.Steps, "CONNECT-UDP tunnel established, response 101");
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyClosesBeforeTheReplyEnds_ReportsProxyConnectAborted()
    {
        var events = new HeadRecordingEvents();

        var (result, _) = await Execute("HTTP/1.1 403 Forb", events);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Proxy CONNECT aborted", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "CONNECT-UDP: no ALPN negotiated", "Establishing HTTP proxy UDP tunnel to 127.0.0.1:45069", "> " + RequestHeadBegin, "Proxy CONNECT aborted", "closing connection #7" },
            events.Steps.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyConnectionHasAnAddress_NamesItInTheEstablishedLine()
    {
        var events = new HeadRecordingEvents();

        await Execute("HTTP/1.1 200 OK\r\n\r\n", events, new IPEndPoint(IPAddress.Parse("192.0.2.9"), 3128));

        CollectionAssert.Contains(events.Steps, "Established connection to 127.0.0.1 (192.0.2.9 port 3128) from  port 0 ");
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyTlsAgreedAProtocol_ReportsItAsNegotiated()
    {
        var events = new HeadRecordingEvents();

        await Execute("HTTP/1.1 403 Forbidden\r\n\r\n", events, applicationProtocol: "http/1.1");

        Assert.AreEqual("CONNECT-UDP: 'http/1.1' negotiated", events.Steps[0]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectToProxyFails_ReportsClosingAndKeepsTheConnectorsFailure()
    {
        var events = new HeadRecordingEvents();
        var failure = ConnectResult.Failed(
            CurlExitCode.CouldntConnect, "Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 after 0 ms: Could not connect to server", timings: null, connectionNumber: 3);
        var connector = new RecordingConnector(failure);

        var result = await new TftpProtocolHandler(DatagramConnector(), connector).ExecuteAsync(Context(events));

        Assert.AreEqual(failure.ErrorMessage, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "closing connection #3" }, events.Steps);
        var target = connector.Targets.Single();
        Assert.AreEqual("127.0.0.1:45069", target.ConnectFailureDestination);
        Assert.AreSame(events, target.Events);
    }

    private static RecordingDatagramConnector DatagramConnector() =>
        new(DatagramOpenResult.Opened(new ScriptedDatagramChannel(new IPEndPoint(IPAddress.Loopback, 69), [])));

    private static TransferContext Context(ITransferEvents events) => new()
    {
        Url = CurlUrl.Parse("tftp://127.0.0.1:45069/hello.txt"),
        Output = new MemoryStream(),
        Proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 45098, null),
        Events = events,
        TimeProvider = new ManualTimeProvider(),
    };

    private async Task<(TransferResult Result, RecordingConnection Connection)> Execute(
        string reply, ITransferEvents events, EndPoint? proxyEndPoint = null, string? applicationProtocol = null)
    {
        var connection = new RecordingConnection(reply, proxyEndPoint);
        var connector = new RecordingConnector(ConnectResult.Connected(connection, null, connectionNumber: 7, applicationProtocol: applicationProtocol));
        TransferResult result;
        using (Diagnostics.Phase("execute"))
        {
            result = await new TftpProtocolHandler(DatagramConnector(), connector).ExecuteAsync(Context(events));
        }

        Diagnostics.Bytes("written to proxy connection", connection.Written);
        StringAssert.StartsWith(Encoding.ASCII.GetString(connection.Written), RequestHeadBegin);
        return (result, connection);
    }

    // Records each info line as its text, and each request or response header as its text after "> " or "< ".
    private sealed class HeadRecordingEvents : ITransferEvents
    {
        public List<string> Steps { get; } = [];

        public void ReportInfo(string text) => Steps.Add(text);

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => Steps.Add("> " + Encoding.Latin1.GetString(bytes).Split("\r\n", 2)[0] + "\r\n");

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => Steps.Add("< " + Encoding.Latin1.GetString(bytes));

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Steps.Add(nameof(ReportConnectionOpened));

        public void ReportConnectionReused(ConnectionReusedEvent reused) => Steps.Add(nameof(ReportConnectionReused));

        public void ReportTlsHandshake(TlsHandshakeEvent handshake) => Steps.Add(nameof(ReportTlsHandshake));

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => Steps.Add(nameof(ReportTlsData));

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => Steps.Add(nameof(ReportDataSent));

        public void ReportDataReceived(ReadOnlySpan<byte> bytes) => Steps.Add(nameof(ReportDataReceived));
    }
}
