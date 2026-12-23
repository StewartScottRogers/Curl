using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <content>
/// Pins STD-607 (BL-7154): a 416 whose <c>Content-Range</c> gives a remote size other than the <c>-C</c> offset ends
/// the transfer with exit 33, and <c>--fail-with-body</c> fails one whose size is the offset. Measured with curl 8.24.0
/// on Windows and Linux on 2026-12-23.
/// </content>
public sealed partial class HttpProtocolHandlerTests
{
    private const string SizeDiffers = "Cannot resume: remote file size differs from offset";

    [TestMethod]
    [DataRow(HttpFailMode.None)]
    [DataRow(HttpFailMode.Fail)]
    [DataRow(HttpFailMode.FailWithBody)]
    public async Task ExecuteAsync_ResumePastTheRemoteSizeAnswered416_FailsAtTheContentRange(HttpFailMode fail)
    {
        const string head = "HTTP/1.1 416 Range Not Satisfiable\r\nServer: s\r\nContent-Range: bytes */10\r\nContent-Length: 4\r\n\r\n";
        foreach (int chunkSize in ChunkSizes)
        {
            MemoryStream output = new();
            MemoryStream headers = new();
            TransferContext context = new()
            {
                Url = ConditionUrl(18607),
                Output = output,
                HeaderOutput = headers,
                ResumeFrom = 19,
                Http = new HttpRequestOptions { Fail = fail },
            };

            TransferResult result = await Handler(QueueConnector.For(Connection(head + "nope", chunkSize, RangeRequest(18607, "19-")))).ExecuteAsync(context);

            Assert.AreEqual(CurlExitCode.RangeError, result.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual(SizeDiffers, result.ErrorMessage);
            Assert.AreEqual(0L, output.Length);
            Assert.AreEqual("HTTP/1.1 416 Range Not Satisfiable\r\nServer: s\r\n", Latin1(headers.ToArray()));
            Assert.AreEqual(416, result.Report!.ResponseCode);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeAtTheRemoteSizeAnswered416UnderFailWithBody_FailsWithExit22AndWritesNoBody()
    {
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = ConditionUrl(18608),
            Output = output,
            ResumeFrom = 10,
            Http = new HttpRequestOptions { Fail = HttpFailMode.FailWithBody },
        };
        const string response = "HTTP/1.1 416 Range Not Satisfiable\r\nContent-Range: bytes */10\r\nContent-Length: 4\r\n\r\nnope";

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536, RangeRequest(18608, "10-")))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 416", result.ErrorMessage);
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeAtTheRemoteSizeAnswered416WithABodyOverMaxFileSize_Succeeds()
    {
        MemoryStream output = new();
        TransferContext context = new() { Url = ConditionUrl(18611), Output = output, ResumeFrom = 10, MaxFileSize = 2 };
        const string response = "HTTP/1.1 416 Range Not Satisfiable\r\nContent-Range: bytes */10\r\nContent-Length: 4\r\n\r\nnope";

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536, RangeRequest(18611, "10-")))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    [DataRow("bytes */10", 1, DisplayName = "the remote size is smaller")]
    [DataRow("bytes */00100", 1, DisplayName = "the remote size is larger, with leading zeros")]
    [DataRow("*/9", 1, DisplayName = "no unit")]
    [DataRow("bytes */87", null, DisplayName = "the remote size is the offset")]
    [DataRow("bytes */*", null, DisplayName = "the remote size is unknown")]
    [DataRow("bytes */", null, DisplayName = "no size")]
    [DataRow("bytes */10x", null, DisplayName = "text after the size")]
    [DataRow("bytes */-5", null, DisplayName = "a negative size")]
    [DataRow("bytes */ 10", null, DisplayName = "a space before the size")]
    [DataRow("bytes */99999999999999999999", null, DisplayName = "a size past 64 bits")]
    [DataRow("bytes 5-9/10", null, DisplayName = "a satisfied range")]
    [DataRow("bytes *", null, DisplayName = "an asterisk only")]
    [DataRow("bytes", null, DisplayName = "neither a digit nor an asterisk")]
    public void FindSizeMismatch_ResumeAnswered416_RefusesOnlyAnotherSize(string contentRange, int? expectedIndex)
    {
        HttpResponseHead head = ResumeAnswer(416, ("Server", "s"), ("content-range", contentRange));

        HttpHeadRefusal? refusal = HttpDownloadConditions.FindSizeMismatch(ResumeFrom(87), sendsBody: false, head);

        Assert.AreEqual(expectedIndex, refusal?.HeaderIndex);
    }

    [TestMethod]
    [DataRow(200, 87L, false, false, DisplayName = "not a 416")]
    [DataRow(416, null, false, false, DisplayName = "no resume")]
    [DataRow(416, 87L, true, false, DisplayName = "-I")]
    [DataRow(416, 87L, false, true, DisplayName = "a request with a body")]
    public void FindSizeMismatch_NotA416ToAResumedGet_RefusesNothing(int statusCode, long? resumeFrom, bool noBody, bool sendsBody)
    {
        HttpHeadRefusal? refusal = HttpDownloadConditions.FindSizeMismatch(
            ResumeFrom(resumeFrom, noBody), sendsBody, ResumeAnswer(statusCode, ("Content-Range", "bytes */10")));

        Assert.IsNull(refusal);
    }

    [TestMethod]
    [DataRow("Content-Range: bytes */10\r\nContent-Length: x\r\n", CurlExitCode.RangeError)]
    [DataRow("Content-Length: x\r\nContent-Range: bytes */10\r\n", CurlExitCode.WeirdServerReply)]
    public async Task ExecuteAsync_416WithTwoRefusedHeaders_FailsWithTheFirst(string headers, CurlExitCode expected)
    {
        TransferContext context = new() { Url = ConditionUrl(18609), Output = new MemoryStream(), ResumeFrom = 19 };

        TransferResult result = await Handler(QueueConnector.For(
            Connection("HTTP/1.1 416 No\r\n" + headers + "\r\n", 65536, RangeRequest(18609, "19-")))).ExecuteAsync(context);

        Assert.AreEqual(expected, result.ExitCode);
    }

    private static TransferContext ResumeFrom(long? offset, bool noBody = false) =>
        new() { Url = ConditionUrl(18610), Output = Stream.Null, ResumeFrom = offset, NoBody = noBody };

    private static HttpResponseHead ResumeAnswer(int statusCode, params (string Name, string Value)[] headers) =>
        new(HttpStatusLine.Parse($"HTTP/1.1 {statusCode} X"), [.. headers.Select(header => new HttpResponseHeader(header.Name, header.Value))], default, default);
}
