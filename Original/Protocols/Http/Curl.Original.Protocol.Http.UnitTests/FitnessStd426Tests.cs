using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-426 on <see cref="HttpProtocolHandler" />: a GOAWAY with NO_ERROR and last stream 0
/// after the response head, then the close, fails with exit 56 saying <c>Failure when receiving data from the
/// peer</c> (curl 8.23.0), not the reset text a GOAWAY with an error code gets.
/// </summary>
[TestClass]
public sealed class FitnessStd426Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_GoAwayNoErrorLastZeroAfterTheHead_Exits56WithTheFailedReceiveText()
    {
        HpackEncoder server = new();
        byte[] script =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "200"), new("content-length", "20")]), isEndStream: false, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(0, Http2ErrorCode.NoError, ReadOnlyMemory<byte>.Empty)),
        ];
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:21626/goaway"),
            Output = new MemoryStream(),
            Events = new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
        };
        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 200 content-length 20, GOAWAY last 0 NO_ERROR");

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For([new ScriptedConnection(script, 65536)]), new SilentAuthenticator()).ExecuteAsync(context);

        Diagnostics.Act("exit code, message, response code", $"{result.ExitCode}, {result.ErrorMessage}, {result.Report!.ResponseCode}");
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Failure when receiving data from the peer", result.ErrorMessage);
        Assert.AreEqual(200, result.Report!.ResponseCode);
    }
}
