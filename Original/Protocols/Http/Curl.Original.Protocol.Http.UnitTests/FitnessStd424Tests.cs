using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins that an HTTP/2 HEADERS frame without <c>:status</c> ends the transfer with exit 92 and curl 8.23.0's
/// invalid-frame line, where Curl exited 8 (STD-424).
/// </summary>
[TestClass]
public sealed class FitnessStd424Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_HeadersWithoutStatus_Exits92WithTheMessagingRuleFrameLine()
    {
        byte[] script =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, Array.Empty<byte>(), isEndStream: false, isEndHeaders: true)),
        ];
        Diagnostics.Arrange("server frames", "SETTINGS, then HEADERS with no :status");

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For([new ScriptedConnection(script, 65536)]), new SilentAuthenticator()).ExecuteAsync(Context());

        Diagnostics.Act("exit code, message", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual("[HTTP2] [1] received invalid frame: FRAME[HEADERS, len=0, hend=1, eos=0], error -532: Violation in HTTP messaging rule", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadersWithoutStatusButWithContentLength_Exits8WithTheMessagingRuleFrameLine()
    {
        byte[] contentLengthThree = [0x5c, 0x01, 0x33];
        byte[] script =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, contentLengthThree, isEndStream: false, isEndHeaders: true)),
        ];
        Diagnostics.Arrange("server frames", "SETTINGS, then HEADERS content-length: 3 with no :status (STD-480)");

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For([new ScriptedConnection(script, 65536)]), new SilentAuthenticator()).ExecuteAsync(Context());

        Diagnostics.Act("exit code, message", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("[HTTP2] [1] received invalid frame: FRAME[HEADERS, len=3, hend=1, eos=0], error -532: Violation in HTTP messaging rule", result.ErrorMessage);
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("http://127.0.0.1:21612/x"),
        Output = new MemoryStream(),
        Events = new RecordingTransferEvents(),
        Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge, UserAgent = "curl/8.24.0" },
    };
}
