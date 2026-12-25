using System.Text;
using Curl.Http3;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins an HTTP/3 response whose body breaks the framing its head promised failing with exit 56 and
/// the closing connection's error, as curl 8.23.0 does (BL-6491, fitness finding STD-337): DATA past
/// <c>content-length</c>, a stream that ends short of it, and any DATA on a 204, a 304 or a response to HEAD.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private const string Http3FramingBrokenMessage = "ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE";

    [TestMethod]
    [DataRow("200", "10", "01234567890123456789", 0, DisplayName = "20 bytes with content-length 10")]
    [DataRow("200", "10", "01234", 5, DisplayName = "5 bytes with content-length 10")]
    [DataRow("204", null, "0123456", 0, DisplayName = "7 bytes on a 204")]
    [DataRow("304", null, "0123456", 0, DisplayName = "7 bytes on a 304")]
    [DataRow("204", "7", "0123456", 0, DisplayName = "7 bytes on a 204 that promises 7")]
    public async Task ExecuteAsync_Http3BodyBreaksTheHeadsFraming_FailsWithExit56AndNothingBeyondContentLengthIsWritten(string status, string? contentLength, string body, int bodyBytesWritten)
    {
        (string, string)[] fields = contentLength is null ? [] : [("content-length", contentLength)];
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head(status, fields), Http3Data(body)));
        using MemoryStream output = new();

        Diagnostics.Arrange("status, content-length, body", $"{status}, {contentLength}, {body}");
        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output));

        WriteResult(result);
        Diagnostics.Assert("exit code", CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(Http3FramingBrokenMessage, result.ErrorMessage);
        Assert.AreEqual(bodyBytesWritten, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3BodyOnAResponseToHead_FailsWithExit56()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200", ("content-length", "7")), Http3Data("0123456")));
        using MemoryStream output = new();

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output, options: new HttpRequestOptions { CustomMethod = "HEAD" }));

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(Http3FramingBrokenMessage, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3BodyFramesTogetherReachContentLength_AreWrittenInFull()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200", ("content-length", "10")), Http3Data("01234"), Http3Data("56789")));
        using MemoryStream output = new();

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output));

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("0123456789", Encoding.Latin1.GetString(output.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3NoBodyOnA204WithoutContentLength_Succeeds()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("204")));
        using MemoryStream output = new();

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3NonNumericContentLength_IsAMalformedFieldNotBrokenFramingOfTheBody()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200", ("content-length", "abc")), Http3Data("0123456")));
        using MemoryStream output = new();

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output));

        // nghttp3 parses content-length as it reads the field and fails the head (BL-6620); the body is never read.
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3NoBodyWantedAndTheStreamEndsAtTheHead_Succeeds()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200", ("content-length", "7"))));
        using MemoryStream output = new();

        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output, noBody: true, options: new HttpRequestOptions { CustomMethod = "HEAD" }));

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }
}
