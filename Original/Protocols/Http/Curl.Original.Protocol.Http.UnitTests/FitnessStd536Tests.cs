using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-536 on <see cref="HttpProtocolHandler" />: an HTTP/2 GOAWAY with an error code whose last
/// stream ID covers the stream does not fail it, even before the response head; curl 8.24.0 (official Windows build,
/// nghttp2 1.72.0) reads the head and body that follow and exits 0, and exits 16 when the server closes instead.
/// </summary>
[TestClass]
public sealed class FitnessStd536Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Http2ErrorCode.ProtocolError)]
    [DataRow(Http2ErrorCode.InternalError)]
    [DataRow(Http2ErrorCode.EnhanceYourCalm)]
    [DataRow(Http2ErrorCode.Http11Required)]
    public async Task ExecuteAsync_ErrorGoAwayCoveringTheStreamBeforeTheHead_ReadsTheResponseAndExitsZero(Http2ErrorCode code)
    {
        (TransferResult result, string body) = await RunAsync(
            Http2FrameFactory.CreateGoAway(1, code, ReadOnlyMemory<byte>.Empty),
            Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([new(":status", "200")]), isEndStream: false, isEndHeaders: true),
            Http2FrameFactory.CreateData(1, "abcdef"u8.ToArray(), isEndStream: true));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("abcdef", body);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorGoAwayCoveringTheStreamThenCloseBeforeTheHead_Exits16WithTheFramingErrorText()
    {
        (TransferResult result, _) = await RunAsync(Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.EnhanceYourCalm, ReadOnlyMemory<byte>.Empty));

        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual("Error in the HTTP2 framing layer", result.ErrorMessage);
    }

    private async Task<(TransferResult Result, string Body)> RunAsync(params Http2Frame[] frames)
    {
        byte[] served =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettingsAcknowledgement()),
            .. frames.SelectMany(Http2FrameCodec.Serialize),
        ];
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:21536/goaway"),
            Output = output,
            Events = new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
        };
        Diagnostics.Arrange("server frames", $"SETTINGS, ACK, {string.Join(", ", frames.Select(frame => frame.Type))}, then close");

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(new ScriptedConnection(served, 65536)), new SilentAuthenticator()).ExecuteAsync(context);

        string body = Encoding.ASCII.GetString(output.ToArray());
        Diagnostics.Act("exit code, message, body", $"{result.ExitCode}, {result.ErrorMessage}, {body}");
        return (result, body);
    }
}
