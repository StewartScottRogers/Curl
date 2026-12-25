using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7275: a GOAWAY with HTTP_1_1_REQUIRED (0xd) that leaves the stream unprocessed sends
/// the request again over HTTP/1.1 on a new connection, as curl 8.24.0 does, and ends with what
/// that connection gets.
/// </summary>
[TestClass]
public sealed class Bl7275Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok", CurlExitCode.Ok, "ok")]
    [DataRow("", CurlExitCode.GotNothing, "")]
    public async Task ExecuteAsync_GoAwayWithHttp11RequiredBelowTheStream_SendsTheRequestAgainOverHttp11(string secondResponse, CurlExitCode expectedExit, string expectedOutput)
    {
        byte[] goAway =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettingsAcknowledgement()),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(0, Http2ErrorCode.Http11Required, ReadOnlyMemory<byte>.Empty)),
        ];
        ScriptedConnection second = new(Encoding.Latin1.GetBytes(secondResponse), 65536);
        QueueConnector connector = QueueConnector.For(new ScriptedConnection(goAway, 65536), second);
        MemoryStream output = new();
        RecordingTransferEvents events = new();
        Diagnostics.Arrange("first connection, second connection", $"GOAWAY last stream 0 HTTP_1_1_REQUIRED, '{secondResponse}'");

        TransferResult result = await new HttpProtocolHandler(connector, new SilentAuthenticator()).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("http://127.0.0.1:21612/x"),
            Output = output,
            Events = events,
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge, UserAgent = "curl/8.24.0" },
        });

        string sent = Encoding.Latin1.GetString(second.Written);
        Diagnostics.Act("exit code, connects, second request", string.Join(", ", result.ExitCode, connector.Targets.Count, sent));
        Diagnostics.Assert("exit code", expectedExit, result.ExitCode);
        Assert.AreEqual(expectedExit, result.ExitCode);
        Assert.AreEqual(2, connector.Targets.Count);
        Assert.AreEqual("GET /x HTTP/1.1\r\nHost: 127.0.0.1:21612\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\n\r\n", sent);
        Assert.AreEqual(expectedOutput, Encoding.Latin1.GetString(output.ToArray()));
        int downgrade = events.Info.IndexOf("Downgrades to HTTP/1.1");
        Assert.AreEqual("HTTP/2 stream 1 reset by curl (error 0xd HTTP_1_1_REQUIRED)", events.Info[downgrade - 1]);
    }
}
