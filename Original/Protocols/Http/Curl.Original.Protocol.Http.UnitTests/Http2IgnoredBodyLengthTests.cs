using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-5947: an HTTP/2 final head that ends the stream although its <c>content-length</c>
/// promises a body fails with exit 92 for <c>-I -X GET</c>, as without <c>-I</c>, and succeeds
/// for <c>-I</c> alone, whose HEAD request is promised no body; and BL-5959: with <c>-I -X GET</c>,
/// a trailer or DATA that ends the stream short of <c>content-length</c> resets the stream
/// with RST_STREAM PROTOCOL_ERROR and succeeds (curl 8.23.0 with nghttp2 1.71 resets the stream where
/// 8.18.0 sent GOAWAY, BL-6493).
/// </summary>
[TestClass]
public sealed class Http2IgnoredBodyLengthTests
{
    private const string HeadEndingShortOfLength = "[HTTP2] [1] received invalid frame: FRAME[HEADERS, len=5, hend=1, eos=1], error -532: Violation in HTTP messaging rule";

    private const string TrailerEndingShortOfLength = "[HTTP2] [1] received invalid frame: FRAME[HEADERS, len=7, hend=1, eos=1], error -532: Violation in HTTP messaging rule";

    private const string EmptyDataEndingShortOfLength = "[HTTP2] [1] received invalid frame: FRAME[DATA, len=0, eos=1, padlen=0], error -532: Violation in HTTP messaging rule";

    private const string DataEndingShortOfLength = "[HTTP2] [1] received invalid frame: FRAME[DATA, len=1, eos=1, padlen=0], error -532: Violation in HTTP messaging rule";

    [TestMethod]
    [DataRow(true, "GET", DisplayName = "-I -X GET")]
    [DataRow(false, null, DisplayName = "GET")]
    public async Task ExecuteAsync_GetWhoseHeadEndsTheStreamShortOfContentLength_ExitsNinetyTwoWithoutTheEmptyHeadLine(bool noBody, string? customMethod)
    {
        (TransferResult result, string output, RecordingTransferEvents events) = await TransferAsync(noBody, customMethod, "200", "3");

        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual(HeadEndingShortOfLength, result.ErrorMessage);
        Assert.AreEqual("HTTP/2 200 \r\ncontent-length: 3\r\n", output);
        CollectionAssert.AreEqual(
            new[] { "< HTTP/2 200 \r\n", "< content-length: 3\r\n", "* " + HeadEndingShortOfLength },
            events.Events.TakeLast(4).Take(3).ToArray());
    }

    [TestMethod]
    [DataRow(null, "200", "3", DisplayName = "-I")]
    [DataRow("GET", "200", "0", DisplayName = "-I -X GET, content-length 0")]
    [DataRow("GET", "304", "3", DisplayName = "-I -X GET, 304")]
    public async Task ExecuteAsync_HeadEndingTheStreamWithNoBodyPromised_ExitsZero(string? customMethod, string status, string contentLength)
    {
        (TransferResult result, string output, RecordingTransferEvents events) = await TransferAsync(noBody: true, customMethod, status, contentLength);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual($"HTTP/2 {status} \r\ncontent-length: {contentLength}\r\n\r\n", output);
        CollectionAssert.DoesNotContain(events.Info, HeadEndingShortOfLength);
    }

    [TestMethod]
    [DataRow(null, DisplayName = "-I")]
    [DataRow("GET", DisplayName = "-I -X GET")]
    public async Task ExecuteAsync_A204WithContentLengthThreeEndingTheStream_ExitsNinetyTwo(string? customMethod)
    {
        (TransferResult result, string output, _) = await TransferAsync(noBody: true, customMethod, "204", "3");

        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode);
        Assert.AreEqual("HTTP/2 204 \r\n", output);
    }

    [TestMethod]
    public async Task ExecuteAsync_IgnoredBodyWhoseTrailerEndsTheStreamShortOfContentLength_ExitsZeroDroppingTheTrailer()
    {
        HpackEncoder server = new();
        byte[] head = Headers(server, isEndStream: false, new(":status", "200"), new("content-length", "3"));
        byte[] trailer = Headers(server, isEndStream: true, new HeaderField("x-t", "v"));

        await AssertResetAsync([.. head, .. trailer], "* " + TrailerEndingShortOfLength, "{ ");
    }

    [TestMethod]
    [DataRow("a", new[] { "{ a", "* " + DataEndingShortOfLength, "{ " }, DisplayName = "one byte")]
    [DataRow("", new[] { "* " + EmptyDataEndingShortOfLength, "{ " }, DisplayName = "empty")]
    public async Task ExecuteAsync_IgnoredBodyWhoseDataEndsTheStreamShortOfContentLength_ExitsZeroResettingTheStream(string data, string[] lines)
    {
        byte[] head = Headers(new HpackEncoder(), isEndStream: false, new(":status", "200"), new("content-length", "3"));
        byte[] body = Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, System.Text.Encoding.Latin1.GetBytes(data), isEndStream: true));

        await AssertResetAsync([.. head, .. body], lines);
    }

    private static async Task AssertResetAsync(byte[] response, params string[] linesAfterTheHead)
    {
        ScriptedConnection connection = new([.. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])), .. response], 65536);

        (TransferResult result, string output, RecordingTransferEvents events) = await TransferAsync(connection, noBody: true, "GET");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("HTTP/2 200 \r\ncontent-length: 3\r\n\r\n", output);
        CollectionAssert.AreEqual(linesAfterTheHead, events.Events.SkipWhile(line => line != "< \r\n").Skip(1).Take(linesAfterTheHead.Length).ToArray());
        // RST_STREAM: length 4, type 3, no flags, stream 1; error 1 (PROTOCOL_ERROR), and no GOAWAY PROTOCOL_ERROR.
        byte[] reset = [0, 0, 4, 3, 0, 0, 0, 0, 1, 0, 0, 0, 1];
        Assert.IsTrue(connection.Written.AsSpan().IndexOf(reset) >= 0, "RST_STREAM PROTOCOL_ERROR on stream 1");
        byte[] goAway = [0, 0, 8, 7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1];
        Assert.AreEqual(-1, connection.Written.AsSpan().IndexOf(goAway), "no GOAWAY PROTOCOL_ERROR: the connection stays up");
    }

    private static byte[] Headers(HpackEncoder server, bool isEndStream, params HeaderField[] fields) =>
        Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode(fields), isEndStream, isEndHeaders: true));

    private static Task<(TransferResult Result, string Output, RecordingTransferEvents Events)> TransferAsync(bool noBody, string? customMethod, string status, string contentLength)
    {
        byte[] scripted =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Headers(new HpackEncoder(), isEndStream: true, new(":status", status), new("content-length", contentLength)),
        ];
        return TransferAsync(new ScriptedConnection(scripted, 65536), noBody, customMethod);
    }

    private static async Task<(TransferResult Result, string Output, RecordingTransferEvents Events)> TransferAsync(IConnection connection, bool noBody, string? customMethod)
    {
        RecordingTransferEvents events = new();
        MemoryStream output = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://h/x"),
            Output = output,
            HeaderOutput = output,
            Events = events,
            NoBody = noBody,
            Http = new HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge, CustomMethod = customMethod },
        };

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator()).ExecuteAsync(context);

        return (result, System.Text.Encoding.Latin1.GetString(output.ToArray()), events);
    }
}
