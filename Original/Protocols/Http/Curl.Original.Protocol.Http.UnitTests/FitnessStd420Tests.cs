using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-420 on <see cref="HttpProtocolHandler" />: an HTTP/2 GOAWAY with an error code whose
/// last stream ID still covers the stream does not cut the body short; curl 8.23.0 reads the stream to its
/// END_STREAM and exits 0.
/// </summary>
[TestClass]
public sealed class FitnessStd420Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Http2ErrorCode.ProtocolError)]
    [DataRow(Http2ErrorCode.InternalError)]
    [DataRow(Http2ErrorCode.EnhanceYourCalm)]
    public async Task ExecuteAsync_GoAwayWithAnErrorCoveringTheStream_FinishesTheBodyAndExitsZero(Http2ErrorCode code)
    {
        HpackEncoder server = new();
        byte[] served =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettingsAcknowledgement()),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "200"), new("content-length", "20")]), isEndStream: false, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, "0123456789"u8.ToArray(), isEndStream: false)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(1, code, ReadOnlyMemory<byte>.Empty)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, "abcdefghij"u8.ToArray(), isEndStream: true)),
        ];
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:23182/goaway"),
            Output = output,
            Events = new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
        };
        Diagnostics.Arrange("server", $"HEADERS 200 content-length 20, DATA 10, GOAWAY last 1 {code}, DATA 10 END_STREAM");

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(new ScriptedConnection(served, 65536)), new SilentAuthenticator()).ExecuteAsync(context);

        Diagnostics.Act("exit code, body", $"{result.ExitCode}, {System.Text.Encoding.ASCII.GetString(output.ToArray())}");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("0123456789abcdefghij", System.Text.Encoding.ASCII.GetString(output.ToArray()));
    }
}
