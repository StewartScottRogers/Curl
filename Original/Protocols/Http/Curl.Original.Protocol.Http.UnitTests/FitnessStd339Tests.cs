using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-339 (BL-6493): with nghttp2 1.71.0, curl 8.23.0 resets the stream for a response
/// header it rejects or a body that does not add up to its <c>content-length</c> and exits 92 with
/// the text of the first message nghttp2 or curl logs; a WINDOW_UPDATE of 0 on the connection ends in GOAWAY and exit 16
/// (nghttp2 <c>session_on_connection_window_update_received</c>); on a stream (BL-6573) nghttp2 1.71.0 also sends GOAWAY
/// (<c>session_on_window_update_received</c>), but curl reports the invalid frame against the stream: exit 92.
/// </summary>
[TestClass]
public sealed class FitnessStd339Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("X-Upper", "1", DisplayName = "upper-case name")]
    [DataRow("connection", "close", DisplayName = "connection: close")]
    [DataRow("transfer-encoding", "chunked", DisplayName = "transfer-encoding: chunked")]
    public async Task ExecuteAsync_ResponseHeaderNghttp2Rejects_ExitsNinetyTwoWithTheInvalidFieldText(string name, string value)
    {
        Http2Frame head = Headers([new(":status", "200"), new(name, value)]);
        Diagnostics.Arrange("server", $"HEADERS :status 200, {name}: {value}");

        (TransferResult result, string written) = await RunAsync(head);

        Diagnostics.Act("exit code, message", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual($"Invalid HTTP header field was received: frame type: 1, stream: 1, name: [{name}], value: [{value}]", result.ErrorMessage);
        StringAssert.Contains(written, "00000403000000000100000001", "RST_STREAM PROTOCOL_ERROR on stream 1");
    }

    [TestMethod]
    public async Task ExecuteAsync_TwoStatusFields_ExitsNinetyTwoWithTheInvalidFieldText()
    {
        Http2Frame head = Headers([new(":status", "200"), new(":status", "200")]);

        (TransferResult result, _) = await RunAsync(head);

        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual("Invalid HTTP header field was received: frame type: 1, stream: 1, name: [:status], value: [200]", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyShorterThanContentLength_ExitsNinetyTwoWithTheMessagingViolationText()
    {
        Http2Frame head = Headers([new(":status", "200"), new("content-length", "20")]);
        Http2Frame data = Http2FrameFactory.CreateData(1, new byte[10], isEndStream: true);
        Diagnostics.Arrange("server", "content-length 20, 10 bytes of DATA ending the stream");

        (TransferResult result, string written) = await RunAsync(head, data);

        Diagnostics.Act("exit code, message", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual("[HTTP2] [1] received invalid frame: FRAME[DATA, len=10, eos=1, padlen=0], error -532: Violation in HTTP messaging rule", result.ErrorMessage);
        StringAssert.Contains(written, "00000403000000000100000001", "RST_STREAM PROTOCOL_ERROR on stream 1");
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyLongerThanContentLength_ExitsNinetyTwoWithTheProtocolErrorText()
    {
        Http2Frame head = Headers([new(":status", "200"), new("content-length", "10")]);
        Http2Frame data = Http2FrameFactory.CreateData(1, new byte[20], isEndStream: true);

        (TransferResult result, _) = await RunAsync(head, data);

        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual("[HTTP2] [1] received invalid frame: FRAME[DATA, len=20, eos=1, padlen=0], error -505: Protocol error", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionWindowUpdateOfZero_ExitsSixteenAsNghttp2ShutsTheConnectionDown()
    {
        Http2Frame windowUpdate = Http2FrameFactory.CreateWindowUpdate(0, 0);
        Diagnostics.Arrange("server", "WINDOW_UPDATE on stream 0 with increment 0");

        (TransferResult result, string written) = await RunAsync(windowUpdate);

        Diagnostics.Act("exit code, message", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual("nghttp2 shuts down connection with error 1: PROTOCOL_ERROR", result.ErrorMessage);
        StringAssert.Contains(written, "000008070000000000" + "00000000" + "00000001", "GOAWAY PROTOCOL_ERROR");
    }

    [TestMethod]
    public async Task ExecuteAsync_StreamWindowUpdateOfZero_ExitsNinetyTwoWithTheInvalidFrameText()
    {
        Http2Frame windowUpdate = Http2FrameFactory.CreateWindowUpdate(1, 0);
        Diagnostics.Arrange("server", "WINDOW_UPDATE on stream 1 with increment 0");

        (TransferResult result, string written) = await RunAsync(windowUpdate);

        Diagnostics.Act("exit code, message", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual("[HTTP2] [1] received invalid frame: FRAME[WINDOW_UPDATE, incr=0], error -505: Protocol error", result.ErrorMessage);
        StringAssert.Contains(written, "000008070000000000" + "00000000" + "00000001", "nghttp2 still shuts the connection down with GOAWAY PROTOCOL_ERROR");
    }

    private static Http2Frame Headers(HeaderField[] fields) =>
        Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode(fields), isEndStream: false, isEndHeaders: true);

    private static async Task<(TransferResult Result, string WrittenHex)> RunAsync(params Http2Frame[] frames)
    {
        byte[] reply = [.. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])), .. frames.SelectMany(Http2FrameCodec.Serialize)];
        ScriptedConnection connection = new(reply, 65536);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:21612/x"),
            Output = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            Events = new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge, UserAgent = "curl/8.23.0" },
        };

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator()).ExecuteAsync(context);

        return (result, Convert.ToHexString(connection.Written));
    }
}
