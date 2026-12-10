using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins that a GOAWAY with an error code that arrives before the response and leaves the stream
/// unprocessed is not retried: curl 8.23.0 sends the request once and exits 92 saying it reset the
/// stream with the GOAWAY's error, and only a GOAWAY with NO_ERROR is a refusal sent again (STD-419).
/// </summary>
[TestClass]
public sealed class FitnessStd419Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Http2ErrorCode.ProtocolError, "HTTP/2 stream 1 reset by curl (error 0x1 PROTOCOL_ERROR)")]
    [DataRow(Http2ErrorCode.InternalError, "HTTP/2 stream 1 reset by curl (error 0x2 INTERNAL_ERROR)")]
    [DataRow(Http2ErrorCode.EnhanceYourCalm, "HTTP/2 stream 1 reset by curl (error 0xb ENHANCE_YOUR_CALM)")]
    public async Task ExecuteAsync_GoAwayWithAnErrorBeforeTheResponse_SendsTheRequestOnceAndExits92(Http2ErrorCode code, string message)
    {
        QueueConnector connector = QueueConnector.For([.. Enumerable.Range(0, 6).Select(_ => new ScriptedConnection(GoAwayLastZero(code), 65536))]);
        Diagnostics.Arrange("every connection", $"GOAWAY last 0 {code}");

        TransferResult result = await new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(Context());

        Diagnostics.Act("exit code, connects, message", string.Join(", ", result.ExitCode, connector.Targets.Count, result.ErrorMessage));
        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual(1, connector.Targets.Count);
        Assert.AreEqual(message, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_GoAwayWithNoErrorBeforeTheResponse_StillSendsTheRequestAgainFiveTimes()
    {
        QueueConnector connector = QueueConnector.For([.. Enumerable.Range(0, 6).Select(_ => new ScriptedConnection(GoAwayLastZero(Http2ErrorCode.NoError), 65536))]);
        Diagnostics.Arrange("every connection", "GOAWAY last 0 NO_ERROR");

        TransferResult result = await new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(Context());

        Diagnostics.Act("exit code, connects, message", string.Join(", ", result.ExitCode, connector.Targets.Count, result.ErrorMessage));
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(6, connector.Targets.Count);
        Assert.AreEqual("Connection died, tried 5 times before giving up", result.ErrorMessage);
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("http://127.0.0.1:21612/x"),
        Output = new MemoryStream(),
        Events = new RecordingTransferEvents(),
        Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge, UserAgent = "curl/8.23.0" },
    };

    private static byte[] GoAwayLastZero(Http2ErrorCode code) =>
    [
        .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
        .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettingsAcknowledgement()),
        .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(0, code, ReadOnlyMemory<byte>.Empty)),
    ];
}
