using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what curl 8.23.0 does when the server resets an HTTP/3 stream after the head and part of a
/// content-length body (fitness finding STD-384, BL-6571): the bytes received are written, then
/// <c>H3_REQUEST_CANCELLED</c> is exit 18 with the reset message, and <c>H3_NO_ERROR</c> ends the
/// stream without nghttp3's FIN check, so the body reader reports the bytes missing, exit 18.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow(0x10cL, "HTTP/3 stream 0 reset by server (error 0x10c REQUEST_CANCELLED)", DisplayName = "H3_REQUEST_CANCELLED")]
    [DataRow(0x100L, "end of response with 5 bytes missing", DisplayName = "H3_NO_ERROR")]
    public async Task ExecuteAsync_Http3ResetAfterPartOfTheBody_WritesWhatArrivedAndFailsWithExit18(long errorCode, string expectedMessage)
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200", ("content-length", "10")), Http3Data("hello")))
        {
            EndException = new MultiplexedStreamResetException(errorCode, "reset"),
        };
        MemoryStream output = new();
        MemoryStream headerOutput = new();

        Diagnostics.Arrange("url", "https://example.com/");
        Diagnostics.Arrange("scenario", "content-length 10, 5 body bytes, then RESET_STREAM");
        Diagnostics.Arrange("errorCode", errorCode);
        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream)))
            .ExecuteAsync(Http3Context("https://example.com/", output, headerOutput));

        WriteResult(result);
        Diagnostics.Assert("(exit code, error text)", (CurlExitCode.PartialFile, expectedMessage), (result.ExitCode, result.ErrorMessage));
        Assert.AreEqual((CurlExitCode.PartialFile, expectedMessage), (result.ExitCode, result.ErrorMessage));
        Diagnostics.Diff("body written", "hello", Latin1(output.ToArray()));
        Assert.AreEqual("hello", Latin1(output.ToArray()));
        Diagnostics.Diff("head written", "HTTP/3 200 \r\ncontent-length: 10\r\n\r\n", Latin1(headerOutput.ToArray()));
        Assert.AreEqual("HTTP/3 200 \r\ncontent-length: 10\r\n\r\n", Latin1(headerOutput.ToArray()));
    }
}
