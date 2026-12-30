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
    public async Task ExecuteAsync_ProxyUnreachableForTheRetry_KeepsTheAnsweredResponseCode()
    {
        TransferResult result = await ExecuteAsync(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        Assert.AreEqual(401, result.Report!.ResponseCode);
        Assert.AreEqual(39 + Challenge.Length, result.Report.HeaderSize);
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

    // The first CONNECT answered 200 with a 39-byte head, then the origin's 401 closes the tunnel; the retry meets second.
    private static async Task<TransferResult> ExecuteAsync(ConnectResult second)
    {
        ConnectResult first = ConnectResult.Connected(new TurnTakingConnection(65536, Challenge), null, proxyConnectResponseCode: 200, proxyConnectHeaderBytes: 39);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("https://example.com/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions { ForwardProxy = new ProxyEndpoint(ProxyKind.Http, "proxy", 8080, null) },
        };

        return await new HttpProtocolHandler(new QueueConnector(first, second), new ScriptedAuthenticator(null, "Basic dTpw")).ExecuteAsync(context);
    }
}
