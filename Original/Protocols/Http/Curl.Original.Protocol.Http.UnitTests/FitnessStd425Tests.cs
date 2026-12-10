using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-425 on <see cref="HttpProtocolHandler" />: an HTTP/2 header block interrupted by
/// a DATA frame fails with exit 16, but the <c>:status</c> decoded before the interruption is still the
/// response code (curl 8.23.0 reports 200).
/// </summary>
[TestClass]
public sealed class FitnessStd425Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_HeaderBlockInterruptedByData_Exits16AndKeepsTheStatusDecodedSoFar()
    {
        byte[] script =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88 }, isEndStream: false, isEndHeaders: false)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, "oops"u8.ToArray(), isEndStream: false)),
        ];
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:21625/contbad"),
            Output = new MemoryStream(),
            Events = events,
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
        };
        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS (:status 200, no END_HEADERS), DATA");

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For([new ScriptedConnection(script, 65536)]), new SilentAuthenticator()).ExecuteAsync(context);

        Diagnostics.Act("exit code, response code", $"{result.ExitCode}, {result.Report!.ResponseCode}");
        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual(200, result.Report!.ResponseCode);
    }
}
