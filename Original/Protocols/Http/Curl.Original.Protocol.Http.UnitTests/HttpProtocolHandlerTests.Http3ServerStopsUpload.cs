using Curl.Http3;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the upload over HTTP/3 stopping when the server has answered and asked the stream to stop
/// sending (STOP_SENDING, RFC 9000 section 3.5), as curl 8.23.0 does (BL-6402, STD-296).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private const int StopSendingBodyLength = 200_000;

    [TestMethod]
    public async Task ExecuteAsync_Http3ServerStopsSendingMidBody_StopsUploadingAndDeliversTheResponse()
    {
        // HEADERS and the first body slice go out; the second slice meets the server's STOP_SENDING.
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("405", ("content-length", "2")), Http3Data("no")))
        {
            WriteException = new MultiplexedStreamResetException(0x100, "stop sending"),
            WritesBeforeWriteException = 2,
        };
        MemoryStream output = new();

        Diagnostics.Arrange("url", "https://example.com/big.bin");
        Diagnostics.Arrange("scenario", "Http3ServerStopsSendingMidBody_StopsUploadingAndDeliversTheResponse");
        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream))).ExecuteAsync(Http3Context(
            "https://example.com/big.bin",
            output,
            options: new HttpRequestOptions { Body = new BytesBody(new byte[StopSendingBodyLength], "application/octet-stream") }));

        WriteResult(result);
        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Diagnostics.Assert("size_upload", (long)Http3StreamConnection.UploadSliceLength, result.Report!.UploadSize);
        Assert.AreEqual((long)Http3StreamConnection.UploadSliceLength, result.Report!.UploadSize);
        Assert.AreEqual("no", Latin1(output.ToArray()));
        Assert.IsFalse(stream.IsEndedByClient, "an upload the server stopped does not end the stream again");
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3ServerStopsSendingBeforeTheFirstSlice_UploadsNothing()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("405", ("content-length", "0"))))
        {
            WriteException = new MultiplexedStreamResetException(0x100, "stop sending"),
            WritesBeforeWriteException = 1,
        };

        Diagnostics.Arrange("url", "https://example.com/big.bin");
        Diagnostics.Arrange("scenario", "Http3ServerStopsSendingBeforeTheFirstSlice_UploadsNothing");
        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream))).ExecuteAsync(Http3Context(
            "https://example.com/big.bin",
            new MemoryStream(),
            options: new HttpRequestOptions { Body = new BytesBody(new byte[StopSendingBodyLength], "application/octet-stream") }));

        WriteResult(result);
        Diagnostics.Assert("exit code, size_upload", (CurlExitCode.Ok, 0L), (result.ExitCode, result.Report!.UploadSize));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_Http3BodyOverTheUploadSlice_GoesOutInSlicesTheLastEndingTheStream()
    {
        FakeMultiplexedStream stream = new(0, Http3Response(Http3Head("200", ("content-length", "0"))));

        Diagnostics.Arrange("url", "https://example.com/big.bin");
        Diagnostics.Arrange("scenario", "Http3BodyOverTheUploadSlice_GoesOutInSlicesTheLastEndingTheStream");
        TransferResult result = await Handler(QuicConnector(new FakeMultiplexedConnection(stream))).ExecuteAsync(Http3Context(
            "https://example.com/big.bin",
            new MemoryStream(),
            options: new HttpRequestOptions { Body = new BytesBody(new byte[StopSendingBodyLength], "application/octet-stream") }));

        WriteResult(result);
        Diagnostics.Assert("exit code, size_upload", (CurlExitCode.Ok, (long)StopSendingBodyLength), (result.ExitCode, result.Report!.UploadSize));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual((long)StopSendingBodyLength, result.Report!.UploadSize);
        List<Http3Frame> frames = await RequestFramesAsync(stream);
        Assert.AreEqual(1 + 4, frames.Count, "the HEADERS frame and four DATA frames of at most one slice");
        Assert.AreEqual(1, stream.EndCount);
        Assert.IsTrue(stream.IsEndedByClient);
    }
}
