using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins an HTTP/3 response with a malformed field section failing with exit 56 and no body, as
/// curl 8.23.0 does (BL-6620, fitness finding STD-421): a connection-specific field (so chunked
/// decoding is never applied to an HTTP/3 body), an uppercase name, and a head with no valid
/// <c>:status</c>.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow("transfer-encoding", "chunked", DisplayName = "transfer-encoding")]
    [DataRow("X-Upper", "1", DisplayName = "uppercase name")]
    [DataRow("connection", "close", DisplayName = "connection")]
    [DataRow("keep-alive", "5", DisplayName = "keep-alive")]
    [DataRow("upgrade", "foo", DisplayName = "upgrade")]
    [DataRow("proxy-connection", "x", DisplayName = "proxy-connection")]
    public async Task ExecuteAsync_Http3ResponseFieldIsMalformed_FailsWithExit56AndWritesNoBody(string name, string value)
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200", (name, value)), Http3Data("5\r\nhello\r\n0\r\n\r\n")));
        using MemoryStream output = new();

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output));

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(Http3FramingBrokenMessage, result.ErrorMessage);
        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3StatusIsNotANumber_FailsWithExit56()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("abc")));

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", new MemoryStream()));

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(Http3FramingBrokenMessage, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3TrailerFieldIsMalformed_FailsWithExit56()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200"), Http3Data("ok"), Http3Head(null, ("Trailer-Upper", "1"))));

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", new MemoryStream()));

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(Http3FramingBrokenMessage, result.ErrorMessage);
    }
}
