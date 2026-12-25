using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// What <c>-w</c> reports when 1xx heads come and the peer closes before a final head (BL-5401):
/// <c>num_headers</c> counts only the last head's lines, none when it has none, as curl 8.24.0 does (BL-7224).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_100Then103ThenClose_ReportsOneHeaderAndSize59()
    {
        await AssertInterimHeadCountAsync("HTTP/1.1 100 Continue\r\n\r\nHTTP/1.1 103 Early\r\nLink: </a>\r\n\r\n", 103, 59, 1);
    }

    [TestMethod]
    public async Task ExecuteAsync_Lone100ThenClose_ReportsNoHeaders()
    {
        await AssertInterimHeadCountAsync("HTTP/1.1 100 Continue\r\n\r\n", 100, 25, 0);
    }

    [TestMethod]
    public async Task ExecuteAsync_Lone103ThenClose_ReportsOneHeader()
    {
        await AssertInterimHeadCountAsync("HTTP/1.1 103 Early\r\nLink: </a>\r\n\r\n", 103, 34, 1);
    }

    [TestMethod]
    public async Task ExecuteAsync_Three102HeadsThenClose_ReportsNoHeaderForTheBareLastHead()
    {
        await AssertInterimHeadCountAsync("HTTP/1.1 102 Processing\r\n\r\nHTTP/1.1 102 Processing\r\nA: b\r\n\r\nHTTP/1.1 102 Processing\r\n\r\n", 102, 87, 0);
    }

    // curl 8.24.0 --http2-prior-knowledge -w %{num_headers}: a 103 nghttp2 refuses for its content-length counts
    // only the fields before that one (BL-7224).
    [TestMethod]
    [DataRow("content-length", "9", "", 0)]
    [DataRow("content-length", "0", "", 0)]
    [DataRow("content-length", "9", "link", 1)]
    public async Task ExecuteAsync_AnHttp2103RefusedForItsContentLength_CountsTheFieldsBeforeIt(string name, string value, string fieldBefore, int headerCount)
    {
        List<HeaderField> fields = [new(":status", "103")];
        if (fieldBefore.Length > 0)
        {
            fields.Add(new(fieldBefore, "a"));
        }

        fields.Add(new(name, value));

        Assert.AreEqual(headerCount, await NumHeadersOfRefusedHttp2HeadsAsync([.. fields]));
    }

    [TestMethod]
    public async Task ExecuteAsync_ABare103RefusedAfterAHeadWithFields_CountsNoHeader()
    {
        int count = await NumHeadersOfRefusedHttp2HeadsAsync(
            [new(":status", "103"), new("link", "a"), new("x", "b")],
            [new(":status", "103"), new("content-length", "9")]);

        Assert.AreEqual(0, count);
    }

    private async Task<int> NumHeadersOfRefusedHttp2HeadsAsync(params HeaderField[][] heads)
    {
        HpackEncoder server = new();
        byte[] served =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. heads.SelectMany(fields => Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode(fields), isEndStream: false, isEndHeaders: true))),
        ];
        TransferResult result = await Handler(QueueConnector.For(new ScriptedConnection(served, 65536)))
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("http://example.com/"),
                Output = new MemoryStream(),
                Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Version = HttpVersionPreference.Http2PriorKnowledge },
            });

        Assert.AreEqual(CurlExitCode.Http2Stream, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(103, result.Report!.ResponseCode);
        return result.Report!.ResponseHeaders.Count + result.Report!.InformationalHeaderCount;
    }

    private async Task AssertInterimHeadCountAsync(string response, int responseCode, int headerSize, int headerCount)
    {
        foreach (int chunkSize in ChunkSizes)
        {
            MemoryStream output = new();
            TransferResult result = await Handler(QueueConnector.For(Connection(response, chunkSize)))
                .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("http://example.com/"), Output = output, HeaderOutput = output });

            Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual(responseCode, result.Report!.ResponseCode, $"Chunk size {chunkSize}");
            Assert.AreEqual(headerSize, result.Report!.HeaderSize, $"Chunk size {chunkSize}");
            Assert.AreEqual(headerCount, result.Report!.ResponseHeaders.Count + result.Report!.InformationalHeaderCount, $"Chunk size {chunkSize}");
            Assert.AreEqual(0, result.Report!.ResponseHeaders.Count, $"Chunk size {chunkSize}: a 1xx head's fields are not response headers");
        }
    }
}
