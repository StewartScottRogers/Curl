using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-437 on <see cref="HttpProtocolHandler" />: a GOAWAY that covers the stream, sent after the
/// response head and followed by a close before any body byte, fails with exit 16 and the framing error text (curl
/// 8.23.0), not exit 18.
/// </summary>
[TestClass]
public sealed class FitnessStd437Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private async Task<(TransferResult Result, long BodyLength)> RunAsync(Http2ErrorCode code, Exception? uncleanClose = null, byte[]? bodyAfter = null)
    {
        HpackEncoder server = new();
        List<byte> script =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "200"), new("content-length", "10")]), isEndStream: false, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(1, code, ReadOnlyMemory<byte>.Empty)),
        ];

        if (bodyAfter is not null)
        {
            script.AddRange(Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, bodyAfter, isEndStream: true)));
        }

        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:21637/goaway"),
            Output = output,
            Events = new RecordingTransferEvents(),
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
        };
        Diagnostics.Arrange("server frames", $"SETTINGS, HEADERS 200 content-length 10, GOAWAY last 1 {code}");
        TransferResult result = await new HttpProtocolHandler(QueueConnector.For([new ScriptedConnection([.. script], 65536, failureAfterResponse: uncleanClose)]), new SilentAuthenticator()).ExecuteAsync(context);
        Diagnostics.Act("exit code, message, body length", $"{result.ExitCode}, {result.ErrorMessage}, {output.Length}");
        return (result, output.Length);
    }

    [TestMethod]
    [DataRow(Http2ErrorCode.NoError, DisplayName = "NO_ERROR")]
    [DataRow(Http2ErrorCode.ProtocolError, DisplayName = "PROTOCOL_ERROR")]
    public async Task ExecuteAsync_GoAwayCoveringTheStreamThenCloseBeforeAnyBody_Exits16WithTheFramingErrorText(Http2ErrorCode code)
    {
        (TransferResult result, long bodyLength) = await RunAsync(code);

        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual("Error in the HTTP2 framing layer", result.ErrorMessage);
        Assert.AreEqual(0, bodyLength);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorGoAwayCoveringTheStreamThenAnUncleanClose_ReportsTheReceiveFailure()
    {
        (TransferResult result, _) = await RunAsync(Http2ErrorCode.ProtocolError, new IOException("connection reset"));

        Assert.AreNotEqual(CurlExitCode.Http2, result.ExitCode);
        Assert.AreNotEqual(CurlExitCode.PartialFile, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorGoAwayCoveringTheStreamThenTheBody_FinishesTheTransfer()
    {
        (TransferResult result, long bodyLength) = await RunAsync(Http2ErrorCode.ProtocolError, bodyAfter: "0123456789"u8.ToArray());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(10, bodyLength);
    }
}
