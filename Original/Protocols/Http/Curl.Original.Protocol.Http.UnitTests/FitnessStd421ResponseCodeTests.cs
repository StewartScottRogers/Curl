using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the response code an HTTP/3 transfer reports when a malformed field follows a valid
/// <c>:status</c>: curl 8.23.0 has read the status line, so <c>%{http_code}</c> is 200 beside the
/// exit 56 (BL-6712, fitness finding STD-421); with no valid <c>:status</c> it stays 0.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow("transfer-encoding", "chunked", DisplayName = "transfer-encoding")]
    [DataRow("X-Upper", "1", DisplayName = "uppercase name")]
    [DataRow("connection", "close", DisplayName = "connection")]
    public async Task ExecuteAsync_Http3ResponseFieldIsMalformedAfterValidStatus_ReportsResponseCode200WithExit56(string name, string value)
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200", (name, value)), Http3Data("hello")));

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", new MemoryStream()));

        WriteResult(result);
        Diagnostics.Act("exit code, response code", $"{result.ExitCode}, {result.Report?.ResponseCode}");
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3StatusIsNotANumber_ReportsResponseCode0WithExit56()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("abc")));

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", new MemoryStream()));

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(0, result.Report?.ResponseCode ?? 0);
    }
}
