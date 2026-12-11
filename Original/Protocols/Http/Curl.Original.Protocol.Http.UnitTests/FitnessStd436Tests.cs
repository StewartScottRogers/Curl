using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-436 on <see cref="HttpProtocolHandler" />: a GOAWAY with an error code and a last stream
/// below the stream, after the response head, fails with exit 92 and the reset text of that code (curl 8.23.0), not
/// exit 56 with the GOAWAY reset text; any body already sent is kept.
/// </summary>
[TestClass]
public sealed class FitnessStd436Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(false, 0, DisplayName = "GOAWAY after the head")]
    [DataRow(true, 10, DisplayName = "GOAWAY after the head and ten body bytes")]
    public async Task ExecuteAsync_GoAwayInternalErrorLastZeroAfterTheHead_Exits92WithTheStreamResetText(bool sendsBody, int expectedBodyLength)
    {
        HpackEncoder server = new();
        List<byte> script =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "200"), new("content-length", "20")]), isEndStream: false, isEndHeaders: true)),
        ];
        if (sendsBody)
        {
            script.AddRange(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, "0123456789"u8.ToArray(), isEndStream: false)));
        }

        script.AddRange(Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(0, Http2ErrorCode.InternalError, ReadOnlyMemory<byte>.Empty)));
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:21636/goaway"),
            Output = output,
            Events = new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
        };
        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 200 content-length 20, optional DATA, GOAWAY last 0 INTERNAL_ERROR");

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For([new ScriptedConnection([.. script], 65536)]), new SilentAuthenticator()).ExecuteAsync(context);

        Diagnostics.Act("exit code, message, body length", $"{result.ExitCode}, {result.ErrorMessage}, {output.Length}");
        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual("HTTP/2 stream 1 reset by curl (error 0x2 INTERNAL_ERROR)", result.ErrorMessage);
        Assert.AreEqual(expectedBodyLength, output.Length);
    }
}
