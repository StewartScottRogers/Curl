using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <c>-L</c> through a 304 that carries a Content-Length body reading that body as an ignored one and
/// reusing the connection for the next hop, as curl 8.23.0 does (BL-6630, fitness finding STD-398).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_FollowingA304WithAContentLengthBody_LeavesTheConnectionReusable()
    {
        ScriptedConnection connection = Connection("HTTP/1.1 304 R\r\nLocation: /echo\r\nContent-Length: 5\r\n\r\nmoved", 65536);
        MemoryStream output = new();
        Diagnostics.Arrange("follow, scripted responses", "True, 304 with Location and Content-Length 5 body moved");

        TransferResult result = await Handler(QueueConnector.For(connection)).ExecuteAsync(FollowContext("http://example.com/redir", output));

        WriteResult(result);
        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("connection reusable", true, connection.IsMarkedReusable);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsTrue(connection.IsMarkedReusable);
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 304 R\r\nLocation: /echo\r\n\r\n", false, false, DisplayName = "no Content-Length")]
    [DataRow("HTTP/1.1 304 R\r\nLocation: /echo\r\nContent-Length: 5\r\n\r\nmoved", true, false, DisplayName = "--ignore-content-length")]
    [DataRow("HTTP/1.1 304 R\r\nLocation: /echo\r\nContent-Length: 5\r\n\r\nmoved", false, true, DisplayName = "-I")]
    [DataRow("HTTP/1.1 304 R\r\nContent-Length: 5\r\n\r\nmoved", false, false, DisplayName = "no Location")]
    public async Task ExecuteAsync_Following304OtherThanWithALengthAndALocation_KeepsTheBodilessReading(string response, bool ignoresContentLength, bool noBody)
    {
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/redir"),
            Output = output,
            NoBody = noBody,
            Http = new HttpRequestOptions { FollowRedirects = true, IgnoreContentLength = ignoresContentLength },
        };
        Diagnostics.Arrange("scripted response, ignore content length, no body", $"{OneLine(response)}, {ignoresContentLength}, {noBody}");

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536))).ExecuteAsync(context);

        WriteResult(result);
        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }
}
