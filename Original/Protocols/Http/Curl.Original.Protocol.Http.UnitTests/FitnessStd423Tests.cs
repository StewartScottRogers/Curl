using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins that a WINDOW_UPDATE that overflows a stream's send window, a PING on a stream and a SETTINGS
/// on a stream end the transfer with exit 92 and curl 8.23.0's invalid-frame line, where Curl exited 16
/// saying nghttp2 shut the connection down (STD-423).
/// </summary>
[TestClass]
public sealed class FitnessStd423Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_WindowUpdateOverflowingTheStreamWindow_Exits92WithTheFlowControlFrameLine()
    {
        Http2Frame frame = new(Http2FrameType.WindowUpdate, Http2FrameFlags.None, 1, new byte[] { 0x7F, 0xFF, 0xFF, 0xFF });

        await AssertExit92Async(frame, "[HTTP2] [1] received invalid frame: FRAME[WINDOW_UPDATE, incr=2147483647], error -524: Flow control error");
    }

    [TestMethod]
    public async Task ExecuteAsync_PingOnAStream_Exits92WithTheProtocolErrorFrameLine()
    {
        Http2Frame frame = new(Http2FrameType.Ping, Http2FrameFlags.None, 1, new byte[8]);

        await AssertExit92Async(frame, "[HTTP2] [1] received invalid frame: FRAME[PING, len=8, ack=0], error -505: Protocol error");
    }

    [TestMethod]
    public async Task ExecuteAsync_SettingsOnAStream_Exits92WithTheProtocolErrorFrameLine()
    {
        Http2Frame frame = new(Http2FrameType.Settings, Http2FrameFlags.None, 1, new byte[] { 0x00, 0x03, 0x00, 0x00, 0x00, 0x0A });

        await AssertExit92Async(frame, "[HTTP2] [1] received invalid frame: FRAME[SETTINGS, len=6], error -505: Protocol error");
    }

    private async Task AssertExit92Async(Http2Frame frame, string message)
    {
        byte[] script =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(frame),
        ];
        Diagnostics.Arrange("server frames", $"SETTINGS, then {frame.Type} on stream {frame.StreamId}");

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For([new ScriptedConnection(script, 65536)]), new SilentAuthenticator()).ExecuteAsync(Context());

        Diagnostics.Act("exit code, message", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("http://127.0.0.1:21612/x"),
        Output = new MemoryStream(),
        Events = new RecordingTransferEvents(),
        Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge, UserAgent = "curl/8.23.0" },
    };
}
