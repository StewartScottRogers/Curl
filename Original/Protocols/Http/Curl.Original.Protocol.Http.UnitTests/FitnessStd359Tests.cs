using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-359 (BL-6514) on <see cref="HttpProtocolHandler" />: curl 8.23.0 words an HTTP/2 stream the
/// server resets as <c>HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)</c> (exit 92), and an HTTP/2
/// connection error nghttp2 shuts the connection down for as
/// <c>nghttp2 shuts down connection with error 3: FLOW_CONTROL_ERROR</c> (exit 16), never the 8.18.0 wording
/// <c>was not closed cleanly ... (err 2)</c> or <c>nghttp2 recv error -902</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd359Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_Http2StreamResetWithInternalErrorMidBody_NamesTheErrorInHexadecimal()
    {
        TransferResult result = await RunAsync(HeadFrame(), Http2FrameFactory.CreateData(1, new byte[100], isEndStream: false), Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.InternalError));

        AssertFailure(result, CurlExitCode.Http2Stream, "HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)");
    }

    [TestMethod]
    public async Task ExecuteAsync_Http2StreamResetWithEnhanceYourCalmBeforeTheHead_NamesTheErrorInLowerCaseHexadecimal()
    {
        TransferResult result = await RunAsync(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.EnhanceYourCalm));

        AssertFailure(result, CurlExitCode.Http2Stream, "HTTP/2 stream 1 reset by server (error 0xb ENHANCE_YOUR_CALM)");
    }

    [TestMethod]
    public async Task ExecuteAsync_Http2SettingsInitialWindowSizeOfTwoToThe31_ShutsDownWithFlowControlError()
    {
        TransferResult result = await RunAsync(Http2FrameFactory.CreateSettings([new(Http2SettingIdentifier.InitialWindowSize, 0x80000000u)]));

        AssertFailure(result, CurlExitCode.Http2, "nghttp2 shuts down connection with error 3: FLOW_CONTROL_ERROR");
    }

    [TestMethod]
    public async Task ExecuteAsync_Http2TwoConnectionWindowUpdatesOverflowTheWindow_ShutsDownWithFlowControlError()
    {
        TransferResult result = await RunAsync(HeadFrame(), Http2FrameFactory.CreateWindowUpdate(0, int.MaxValue), Http2FrameFactory.CreateWindowUpdate(0, int.MaxValue));

        AssertFailure(result, CurlExitCode.Http2, "nghttp2 shuts down connection with error 3: FLOW_CONTROL_ERROR");
    }

    private void AssertFailure(TransferResult result, CurlExitCode exitCode, string message)
    {
        Diagnostics.Assert("exit code, message", $"{exitCode}, {message}", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
    }

    private static Http2Frame HeadFrame() =>
        Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([new(":status", "200"), new("content-length", "1000")]), isEndStream: false, isEndHeaders: true);

    private static async Task<TransferResult> RunAsync(params Http2Frame[] frames)
    {
        byte[] response =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettingsAcknowledgement()),
            .. frames.SelectMany(frame => Http2FrameCodec.Serialize(frame)),
        ];
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://example.com/x"),
            Output = new MemoryStream(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
        };

        return await new HttpProtocolHandler(QueueConnector.For(new ScriptedConnection(response, 65536)), new SilentAuthenticator()).ExecuteAsync(context);
    }
}
