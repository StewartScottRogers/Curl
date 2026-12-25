using System.Net;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// Pins STD-610 (BL-7174): <c>-H "Transfer-Encoding: chunked"</c> on a request with no body of its own sends the empty
/// last chunk, but leaves the request without a body for <c>-C</c>, <c>-r</c>, the authentication probes and
/// <c>--aws-sigv4</c>. Measured with curl 8.24.0 on Windows on 2026-12-23.
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    private const string ChunkedHeader = "Transfer-Encoding: chunked";
    private const string LastChunk = "0\r\n\r\n";

    [TestMethod]
    [DataRow(null, "GET", "3-", DisplayName = "-C 3")]
    [DataRow("PUT", "PUT", "3-", DisplayName = "-C 3 -X PUT")]
    public async Task ExecuteAsync_HeaderOnlyChunkedResumeHonoured_SendsRangeAndWritesTheRest(string? customMethod, string method, string range)
    {
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = ConditionUrl(18620),
            Output = output,
            ResumeFrom = 3,
            Http = new HttpRequestOptions { CustomMethod = customMethod, Headers = [ChunkedHeader] },
        };
        const string response = "HTTP/1.1 206 Partial Content\r\nContent-Range: bytes 3-9/10\r\nContent-Length: 7\r\n\r\n3456789";

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536, ChunkedRequest(18620, method, range)))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("3456789", Latin1(output.ToArray()));
    }

    [TestMethod]
    [DataRow(null, "GET", DisplayName = "-C 3")]
    [DataRow("PUT", "PUT", DisplayName = "-C 3 -X PUT")]
    public async Task ExecuteAsync_HeaderOnlyChunkedResumeIgnored_FailsWithExit33(string? customMethod, string method)
    {
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = ConditionUrl(18621),
            Output = output,
            ResumeFrom = 3,
            Http = new HttpRequestOptions { CustomMethod = customMethod, Headers = [ChunkedHeader] },
        };

        TransferResult result = await Handler(QueueConnector.For(Connection(
            "HTTP/1.1 200 OK\r\nContent-Length: 10\r\n\r\n0123456789", 65536, ChunkedRequest(18621, method, "3-")))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.RangeError, result.ExitCode);
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeaderOnlyChunkedRange_SendsTheRange()
    {
        TransferContext context = new()
        {
            Url = ConditionUrl(18622),
            Output = new MemoryStream(),
            RangeText = "3-9",
            Http = new HttpRequestOptions { Headers = [ChunkedHeader] },
        };

        TransferResult result = await Handler(QueueConnector.For(Connection(
            "HTTP/1.1 206 Partial Content\r\nContent-Length: 7\r\n\r\n3456789", 65536, ChunkedRequest(18622, "GET", "3-9")))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("bytes */10", 10L, CurlExitCode.Ok, DisplayName = "the file is complete, -f passes")]
    [DataRow("bytes */10", 3L, CurlExitCode.RangeError, DisplayName = "the remote size differs")]
    public async Task ExecuteAsync_HeaderOnlyChunkedResumeAnswered416_EndsAsAGetDoes(string contentRange, long resumeFrom, CurlExitCode expected)
    {
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = ConditionUrl(18623),
            Output = output,
            ResumeFrom = resumeFrom,
            Http = new HttpRequestOptions { Fail = HttpFailMode.Fail, Headers = [ChunkedHeader] },
        };
        string response = $"HTTP/1.1 416 No\r\nContent-Range: {contentRange}\r\nContent-Length: 4\r\n\r\nnope";

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536, ChunkedRequest(18623, "GET", $"{resumeFrom}-")))).ExecuteAsync(context);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    [DataRow(HttpAuthSchemes.Digest, null, DisplayName = "--digest")]
    [DataRow(HttpAuthSchemes.Ntlm, "NTLM TlRMTVNTUAABAAAAB4IIogAAAAAAAAAAAAAAAAAAAAA=", DisplayName = "--ntlm")]
    public async Task ExecuteAsync_HeaderOnlyChunkedPutWithAuthentication_SendsOneRequestWithoutAProbe(HttpAuthSchemes scheme, string? firstAuthorization)
    {
        TurnTakingConnection connection = new(int.MaxValue, OkHead + "ok");
        TransferContext context = new()
        {
            Url = ConditionUrl(18624),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("a", "b"),
            Http = new HttpRequestOptions { AuthSchemes = scheme, CustomMethod = "PUT", Headers = [ChunkedHeader] },
        };

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), new ScriptedAuthenticator(firstAuthorization, null)).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        string authorization = firstAuthorization is null ? string.Empty : $"Authorization: {firstAuthorization}\r\n";
        Assert.AreEqual(
            $"PUT /f HTTP/1.1\r\nHost: 127.0.0.1:18624\r\n{authorization}User-Agent: curl/8.24.0\r\nAccept: */*\r\n{ChunkedHeader}\r\n\r\n{LastChunk}",
            connection.Written);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeaderOnlyChunkedAwsSigV4_SignsItAsAGet()
    {
        ScriptedAuthenticator authenticator = new(SignedValue, null);
        TransferContext context = new()
        {
            Url = ConditionUrl(18625),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions { AwsSigV4 = "aws:amz:r:s3", Headers = [ChunkedHeader] },
        };

        await new HttpProtocolHandler(QueueConnector.For(new TurnTakingConnection(int.MaxValue, OkHead + "ok")), authenticator).ExecuteAsync(context);

        Assert.IsTrue(authenticator.Calls.Single().Request.AwsSigV4!.IsGetOrHead);
    }

    private static string ChunkedRequest(int port, string method, string range) =>
        $"{method} /f HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\nRange: bytes={range}\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\n{ChunkedHeader}\r\n\r\n{LastChunk}";
}
