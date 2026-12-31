using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// A decoding failure inside a chunked body that has no message of its own. Every message,
/// exit code and output was measured on curl 8.22.0 with <c>--compressed -v</c> against
/// <c>Record-CurlExchange.ps1</c> (BL-6114 Notes).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private const string ChunkedFailed = "Failed reading the chunked-encoded stream";

    /// <summary>A Zstandard frame header followed by a block of the reserved type.</summary>
    private const string ZstandardReservedBlock = "28B52FFD20052F000068656C6C6F";

    /// <summary>A Zstandard frame of <c>hello</c> followed by <c>junk</c>.</summary>
    private const string ZstandardHelloThenJunk = "28B52FFD200529000068656C6C6F6A756E6B";

    private const string CorruptBrotli = "FFFFFFFFFFFFFFFF";

    [TestMethod]
    [DataRow("zstd", ZstandardReservedBlock, CurlExitCode.BadContentEncoding, "", DisplayName = "corrupt zstd")]
    [DataRow("zstd", ZstandardHelloThenJunk, CurlExitCode.BadContentEncoding, "hello", DisplayName = "zstd, then junk")]
    [DataRow("br", CorruptBrotli, CurlExitCode.BadContentEncoding, "", DisplayName = "corrupt br")]
    [DataRow("br", BrotliHello + "58595A", CurlExitCode.WriteError, "hello", DisplayName = "br, then XYZ")]
    public async Task ExecuteAsync_ChunkedBodyFailingToDecodeWithNoMessageOfItsOwn_FailsWithTheChunkedMessage(
        string coding, string encodedHex, CurlExitCode exitCode, string body)
    {
        byte[] encoded = HttpContentDecoderTests.Bytes(encodedHex);
        string response = $"HTTP/1.1 200 OK\r\nContent-Encoding: {coding}\r\nTransfer-Encoding: chunked\r\n\r\n"
            + $"{encoded.Length:x}\r\n{Latin1(encoded)}\r\n0\r\n\r\n";
        const string expected = "GET /a HTTP/1.1\r\n" + LoopbackHeaders + "Accept-Encoding: deflate, gzip, br, zstd\r\n\r\n";
        foreach (int chunkSize in ChunkSizes)
        {
            MemoryStream output = new();
            RecordingTransferEvents events = new();
            TransferContext context = new()
            {
                Url = CurlUrl.Parse(LoopbackUrl),
                Output = output,
                Http = new HttpRequestOptions { Compressed = true },
                Events = events,
            };
            WriteEncodingArrange(chunkSize, response, "--compressed");

            TransferResult result = await Handler(QueueConnector.For(Connection(response, chunkSize, expected)))
                .ExecuteAsync(context);

            WriteResult(result);
            Diagnostics.Assert("error text", ChunkedFailed, result.ErrorMessage);
            Diagnostics.Assert("body", body, Latin1(output.ToArray()));
            Assert.AreEqual(exitCode, result.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual(ChunkedFailed, result.ErrorMessage, $"Chunk size {chunkSize}");
            Assert.AreEqual(body, Latin1(output.ToArray()), $"Chunk size {chunkSize}");
            Assert.ContainsSingle(line => line == ChunkedFailed, events.Info, $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    [DataRow("gzip", "Error while processing content unencoding: incorrect header check", "Gzip stream ended before completion", DisplayName = "gzip")]
    [DataRow("deflate", "Error while processing content unencoding: invalid block type", "Deflate stream ended before completion", DisplayName = "deflate")]
    public async Task ExecuteAsync_BodyZlibRefuses_NamesTheStreamAsEndedAfterTheFailure(string coding, string failure, string ended)
    {
        // curl 8.24.0 -v --compressed: the zlib line, the chunked line for a chunked body, then the ended line (BL-7676).
        const string body = "notdeflate";
        foreach (bool chunked in new[] { false, true })
        {
            string response = $"HTTP/1.1 200 OK\r\nContent-Encoding: {coding}\r\n"
                + (chunked ? $"Transfer-Encoding: chunked\r\n\r\n{body.Length:x}\r\n{body}\r\n0\r\n\r\n" : $"Content-Length: {body.Length}\r\n\r\n{body}");
            const string expected = "GET /a HTTP/1.1\r\n" + LoopbackHeaders + "Accept-Encoding: deflate, gzip, br, zstd\r\n\r\n";
            RecordingTransferEvents events = new();
            TransferContext context = new()
            {
                Url = CurlUrl.Parse(LoopbackUrl),
                Output = new MemoryStream(),
                Http = new HttpRequestOptions { Compressed = true },
                Events = events,
            };
            WriteEncodingArrange(1000, response, "--compressed");

            TransferResult result = await Handler(QueueConnector.For(Connection(response, 1000, expected)))
                .ExecuteAsync(context);

            WriteResult(result);
            Assert.AreEqual(failure, result.ErrorMessage, $"chunked {chunked}");
            string[] lines = chunked ? [failure, ChunkedFailed, ended] : [failure, ended];
            CollectionAssert.AreEqual(lines, events.Info.SkipWhile(line => line != failure).Take(lines.Length).ToArray(), $"chunked {chunked}");
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_ChunkedBodyOverTheMaximumFileSize_SaysTheChunkedStreamFailedAfterTheLimit()
    {
        // curl 8.24.0 -v --max-filesize 2: "* Exceeded ...", "* Failed reading the chunked-encoded stream" (BL-7668).
        const string response = "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n5\r\nhello\r\n0\r\n\r\n";
        const string exceeded = "Exceeded the maximum allowed file size (2) with 2 bytes";
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(LoopbackUrl),
            Output = new MemoryStream(),
            MaxFileSize = 2,
            Events = events,
        };
        WriteEncodingArrange(1000, response, "--max-filesize 2");

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 1000, "GET /a HTTP/1.1\r\n" + LoopbackHeaders + "\r\n")))
            .ExecuteAsync(context);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
        Assert.AreEqual(exceeded, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { exceeded, ChunkedFailed }, events.Info.SkipWhile(line => line != exceeded).Take(2).ToArray());
    }
}
