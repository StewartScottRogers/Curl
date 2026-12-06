using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-315 on <see cref="HttpProtocolHandler" />: an HTTP/2 GOAWAY with an
/// error code part way through a response body ends the transfer as a partial file (exit 18),
/// where one before the final head stays exit 56 (CGR-272).
/// </summary>
[TestClass]
public sealed class FitnessStd315Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_Http2GoAwayWithAnErrorAfterPartOfTheBody_FailsWithExit18AndKeepsWhatArrived()
    {
        HpackEncoder server = new();
        byte[] served =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettingsAcknowledgement()),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "200"), new("content-length", "100")]), isEndStream: false, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, "12345"u8.ToArray(), isEndStream: false)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.ProtocolError, ReadOnlyMemory<byte>.Empty)),
        ];
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:23181/goaway-err"),
            Output = output,
            Events = new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
        };
        Diagnostics.Arrange("server", "HEADERS 200 content-length 100, DATA 5 bytes, GOAWAY last 1 PROTOCOL_ERROR");

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(new ScriptedConnection(served, 65536)), new SilentAuthenticator()).ExecuteAsync(context);

        Diagnostics.Act("exit code, message, body", $"{result.ExitCode}, {result.ErrorMessage}, {output.Length}");
        Diagnostics.Assert("exit code", CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual(5, output.Length);
    }
}
