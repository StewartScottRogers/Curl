using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness findings STD-459 and STD-460 on <see cref="HttpProtocolHandler" />: an HTTP/2 server that answers
/// a body still being uploaded with a whole response and then RST_STREAM. Any code but NO_ERROR fails the
/// transfer with exit 92 after the body (curl 8.23.0), NO_ERROR ends it cleanly, and the upload size counts the
/// bytes sent, not the whole body (BL-6712).
/// </summary>
[TestClass]
public sealed class FitnessStd459Tests
{
    private const int BodyLength = 200000;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("200", Http2ErrorCode.Cancel, 92, DisplayName = "200 then CANCEL")]
    [DataRow("413", Http2ErrorCode.Cancel, 92, DisplayName = "413 then CANCEL")]
    [DataRow("413", Http2ErrorCode.NoError, 0, DisplayName = "413 then NO_ERROR")]
    public async Task ExecuteAsync_CompleteResponseThenResetWhileTheBodyIsUploading_FailsOnlyForAnErrorCode(string status, Http2ErrorCode code, int expectedExit)
    {
        MemoryStream output = new();

        TransferResult result = await UploadAsync(status, code, output);

        Diagnostics.Act("exit code, message, body", $"{(int)result.ExitCode}, {result.ErrorMessage}, {System.Text.Encoding.ASCII.GetString(output.ToArray())}");
        Assert.AreEqual(expectedExit, (int)result.ExitCode);
        Assert.AreEqual("nope", System.Text.Encoding.ASCII.GetString(output.ToArray()));
        if (expectedExit != 0)
        {
            Assert.AreEqual("HTTP/2 stream 1 reset by server (error 0x8 CANCEL)", result.ErrorMessage);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_UnwantedBodyEndsTheResponseThenResetNoErrorWhileTheBodyIsUploading_EndsTheTransferCleanly()
    {
        MemoryStream output = new();

        TransferResult result = await UploadAsync("200", Http2ErrorCode.NoError, output, ignoresBody: true);

        Diagnostics.Act("exit code, message", $"{(int)result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResponseEndsTheStreamBeforeTheBodyWasSent_ReportsOnlyTheBytesSentAsUploaded()
    {
        TransferResult result = await UploadAsync("413", Http2ErrorCode.NoError, new MemoryStream());

        Diagnostics.Act("upload size", result.Report!.UploadSize);
        Assert.IsTrue(result.Report!.UploadSize is > 0 and < BodyLength, $"UploadSize {result.Report.UploadSize}");
    }

    private static async Task<TransferResult> UploadAsync(string status, Http2ErrorCode code, MemoryStream output, bool ignoresBody = false)
    {
        HpackEncoder server = new();
        byte[] script =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", status), new("content-length", "4")]), isEndStream: false, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, "nope"u8.ToArray(), isEndStream: !ignoresBody)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, code)),
        ];
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:21647/early"),
            Output = output,
            NoBody = ignoresBody,
            Events = new RecordingTransferEvents(),
            Http = new HttpRequestOptions
            {
                Version = HttpVersionPreference.Http2PriorKnowledge,
                Body = new BytesBody(new byte[BodyLength], "application/octet-stream"),
            },
        };

        return await new HttpProtocolHandler(QueueConnector.For([new ScriptedConnection(script, 65536)]), new SilentAuthenticator()).ExecuteAsync(context);
    }
}
