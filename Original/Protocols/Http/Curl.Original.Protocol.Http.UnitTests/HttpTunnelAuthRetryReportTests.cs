using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// The <c>-w</c> values of an authentication retry that needs a second CONNECT, because the origin's 401 closed the tunnel,
/// as curl 8.24.0 prints them (measured, BL-7639).
/// </summary>
[TestClass]
public sealed class HttpTunnelAuthRetryReportTests
{
    private const string Challenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=x\r\nContent-Type: text/a\r\nConnection: close\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    [DataRow(403, 2, 67L, 403, 2)]
    [DataRow(0, 0, 0L, 200, 4)]
    public async Task ExecuteAsync_SecondConnectFails_ReportsNoResponseCodeAndAddsItsReplyToTheHeaderSize(
        int replyStatus, int replyHeaders, long replyBytes, int httpConnect, int headerCount)
    {
        ConnectResult refused = ConnectResult.Failed(
            CurlExitCode.CouldntConnect, "CONNECT tunnel failed", null, 0, replyStatus, connectReplyHeadersStored: replyHeaders, proxyConnectHeaderBytes: replyBytes)
            .WithTcpConnectedBeforeFailure(true);

        TransferResult result = await ExecuteAsync(refused);

        TransferReport report = result.Report!;
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(0, report.ResponseCode);
        Assert.AreEqual(httpConnect, report.ProxyConnectResponseCode);
        Assert.AreEqual(39 + Challenge.Length + replyBytes, report.HeaderSize);
        Assert.AreEqual(headerCount, report.HeaderCount);
        Assert.AreEqual("text/a", report.ContentType);
    }

    [TestMethod]
    [DataRow(200, 9L, 200, DisplayName = "garbage")]
    [DataRow(403, 18L, 403, DisplayName = "a status line and no header")]
    public async Task ExecuteAsync_SecondConnectRepliesWithNoHeader_ReportsNoHeader(int replyStatus, long replyBytes, int httpConnect)
    {
        ConnectResult refused = ConnectResult.Failed(
            CurlExitCode.WeirdServerReply, "Invalid response header", null, 0, replyStatus == 200 ? 0 : replyStatus, proxyConnectHeaderBytes: replyBytes)
            .WithTcpConnectedBeforeFailure(true);

        TransferResult result = await ExecuteAsync(refused);

        Assert.AreEqual(0, result.Report!.HeaderCount);
        Assert.AreEqual(httpConnect, result.Report.ProxyConnectResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_SecondTunnelOpensWithNoHeaderAndTheServerSaysNothing_ReportsNoHeaderAndNoResponseCode()
    {
        ConnectResult second = ConnectResult.Connected(new TurnTakingConnection(65536, string.Empty), null, proxyConnectResponseCode: 200, proxyConnectHeaderBytes: 19);

        TransferResult result = await ExecuteAsync(second);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(0, result.Report!.HeaderCount);
        Assert.AreEqual(0, result.Report.ResponseCode);
        Assert.AreEqual("text/a", result.Report.ContentType);
    }

    // curl 8.24.0 retries a kept connection that says nothing on a new one. Through a tunnel that is another CONNECT, and
    // %{http_code} is 000; without one it stays the 401's (measured, BL-7645).
    [TestMethod]
    [DataRow(true, 0, DisplayName = "through a tunnel")]
    [DataRow(false, 401, DisplayName = "direct")]
    public async Task ExecuteAsync_KeptConnectionAndItsReplacementSayNothing_ReportsTheResponseCodeCurlDoes(bool tunnelled, int responseCode)
    {
        const string KeptChallenge = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Basic realm=x\r\nContent-Length: 0\r\n\r\n";
        int connectCode = tunnelled ? 200 : 0;
        ConnectResult first = ConnectResult.Connected(new TurnTakingConnection(65536, KeptChallenge), null, proxyConnectResponseCode: connectCode);
        ConnectResult second = ConnectResult.Connected(new TurnTakingConnection(65536, string.Empty), null, proxyConnectResponseCode: connectCode);

        TransferResult result = await ExecuteAsync(first, second, tunnelled);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(responseCode, result.Report!.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_NewDirectConnectionForTheRetrySaysNothing_KeepsTheAnsweredResponseCode()
    {
        ConnectResult first = ConnectResult.Connected(new TurnTakingConnection(65536, Challenge), null);
        ConnectResult second = ConnectResult.Connected(new TurnTakingConnection(65536, string.Empty), null);

        TransferResult result = await ExecuteAsync(first, second, tunnelled: false);

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(401, result.Report!.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyUnreachableForTheRetry_KeepsTheAnsweredResponseCode()
    {
        TransferResult result = await ExecuteAsync(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        Assert.AreEqual(401, result.Report!.ResponseCode);
        Assert.AreEqual(39 + Challenge.Length, result.Report.HeaderSize);
        Assert.AreEqual(4, result.Report.HeaderCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_SecondConnectOpensTheTunnel_AddsBothRepliesToTheHeaderSize()
    {
        const string Accepted = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n";
        ConnectResult second = ConnectResult.Connected(new TurnTakingConnection(65536, Accepted), null, proxyConnectResponseCode: 200, proxyConnectHeaderBytes: 47);

        TransferResult result = await ExecuteAsync(second);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(39 + Challenge.Length + 47 + Accepted.Length, result.Report!.HeaderSize);
    }

    // A SOCKS proxy sends no CONNECT, so the 401's code stays, whether the second connect stops in the SOCKS
    // exchange or in the TLS handshake after it (measured, BL-7688).
    [TestMethod]
    [DataRow(ProxyKind.Socks4, "http://example.com/")]
    [DataRow(ProxyKind.Socks4a, "https://example.com/")]
    [DataRow(ProxyKind.Socks5, "http://example.com/")]
    [DataRow(ProxyKind.Socks5Hostname, "https://example.com/")]
    public async Task ExecuteAsync_SecondConnectTimesOutThroughASocksProxy_KeepsTheAnsweredResponseCode(ProxyKind kind, string url)
    {
        ConnectResult first = ConnectResult.Connected(new TurnTakingConnection(65536, Challenge), null);
        ConnectResult timedOut = ConnectResult.Failed(CurlExitCode.OperationTimedOut, "Connection timed out").WithTcpConnectedBeforeFailure(true);

        TransferResult result = await ExecuteAsync(first, timedOut, url, new ProxyEndpoint(kind, "proxy", 1080, null));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(401, result.Report!.ResponseCode);
        Assert.IsFalse(result.Report.FailedInTunnelConnect);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http10)]
    [DataRow(ProxyKind.Https)]
    public async Task ExecuteAsync_SecondConnectFailsThroughAnyHttpProxy_ReportsNoResponseCode(ProxyKind kind)
    {
        ConnectResult first = ConnectResult.Connected(new TurnTakingConnection(65536, Challenge), null, proxyConnectResponseCode: 200);
        ConnectResult timedOut = ConnectResult.Failed(CurlExitCode.OperationTimedOut, "Connection timed out").WithTcpConnectedBeforeFailure(true);

        TransferResult result = await ExecuteAsync(first, timedOut, "https://example.com/", new ProxyEndpoint(kind, "proxy", 8080, null));

        Assert.AreEqual(0, result.Report!.ResponseCode);
        Assert.IsTrue(result.Report.FailedInTunnelConnect);
    }

    // The first CONNECT answered 200 with a 39-byte head, then the origin's 401 closes the tunnel; the retry meets second.
    private static Task<TransferResult> ExecuteAsync(ConnectResult second) =>
        ExecuteAsync(
            ConnectResult.Connected(new TurnTakingConnection(65536, Challenge), null, proxyConnectResponseCode: 200, proxyConnectHeaderBytes: 39),
            second,
            tunnelled: true);

    private static Task<TransferResult> ExecuteAsync(ConnectResult first, ConnectResult second, bool tunnelled) =>
        ExecuteAsync(
            first,
            second,
            tunnelled ? "https://example.com/" : "http://example.com/",
            tunnelled ? new ProxyEndpoint(ProxyKind.Http, "proxy", 8080, null) : null);

    private static async Task<TransferResult> ExecuteAsync(ConnectResult first, ConnectResult second, string url, ProxyEndpoint? proxy)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions { ForwardProxy = proxy },
        };

        return await new HttpProtocolHandler(new QueueConnector(first, second), new ScriptedAuthenticator(null, "Basic dTpw")).ExecuteAsync(context);
    }
}
