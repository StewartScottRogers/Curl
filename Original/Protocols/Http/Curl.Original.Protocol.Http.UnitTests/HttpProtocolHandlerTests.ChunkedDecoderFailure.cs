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
}
