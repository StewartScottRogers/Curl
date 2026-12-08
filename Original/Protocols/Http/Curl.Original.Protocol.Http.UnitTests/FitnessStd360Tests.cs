using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-360 on <see cref="HttpProtocolHandler" /> over <see cref="Http2StreamConnection" /> with
/// TLS: a server that answers every request with GOAWAY (NO_ERROR, last stream 0) and then ends the
/// connection without <c>close_notify</c> has refused the stream, so the request is sent again on
/// a new connection until six requests have gone, and the transfer then fails with exit 56 and
/// <c>Connection died, tried 5 times before giving up</c>, as over h2c.
/// </summary>
[TestClass]
public sealed class FitnessStd360Tests
{
    private const string SchannelMissingCloseNotify = "schannel: server closed abruptly (missing close_notify)";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(65536)]
    [DataRow(1)]
    public async Task ExecuteAsync_Http2GoAwayLastStreamZeroThenMissingCloseNotifyEveryTime_GivesUpAfterSixRequestsWithExit56(int chunkSize)
    {
        ScriptedConnection[] connections = [.. Enumerable.Range(0, 6).Select(_ => new ScriptedConnection(GoAwayLastStreamZero(), chunkSize, failureAfterResponse: new MissingCloseNotifyException(SchannelMissingCloseNotify)) { IsSecure = true })];
        QueueConnector connector = QueueConnector.For(connections);
        Diagnostics.Arrange("every connection", $"GOAWAY last 0 NO_ERROR, then {SchannelMissingCloseNotify}, reads of {chunkSize}");

        TransferResult result = await new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(Context());

        Diagnostics.Act("exit code, connects, message", string.Join(", ", result.ExitCode, connector.Targets.Count, result.ErrorMessage));
        Diagnostics.Assert("exit code", CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(6, connector.Targets.Count);
        Assert.AreEqual("Connection died, tried 5 times before giving up", result.ErrorMessage);
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("http://127.0.0.1:21612/goaway0"),
        Output = new MemoryStream(),
        Events = new RecordingTransferEvents(),
        Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge, UserAgent = "curl/8.23.0" },
    };

    private static byte[] GoAwayLastStreamZero() =>
    [
        .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
        .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettingsAcknowledgement()),
        .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(0, Http2ErrorCode.NoError, ReadOnlyMemory<byte>.Empty)),
    ];
}
