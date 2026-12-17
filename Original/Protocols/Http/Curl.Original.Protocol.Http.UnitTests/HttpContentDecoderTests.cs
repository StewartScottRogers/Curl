using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="HttpContentDecoder" /> and <see cref="HttpContentCodingDecoder" /> against
/// curl 8.21.0 (mingw, Schannel) run with <c>--compressed</c> against a loopback server that
/// sent each body below (BL-177 Notes). Every body is fed in 1-byte, 7-byte and whole pieces
/// and must decode the same.
/// </summary>
[TestClass]
public sealed class HttpContentDecoderTests
{
    /// <summary><c>hello</c> as gzip, as sent to curl.</summary>
    internal const string Gzip = "1F8B080000000000000ACB48CDC9C9070086A6103605000000";

    /// <summary><c>hello</c> as zlib-wrapped deflate, as sent to curl.</summary>
    internal const string ZLib = "789CCB48CDC9C90700062C0215";

    /// <summary><c>hello</c> as raw deflate, as sent to curl.</summary>
    internal const string RawDeflate = "CB48CDC9C90700";

    /// <summary><c>hello</c> as Brotli, as sent to curl.</summary>
    internal const string Brotli = "0B028068656C6C6F03";

    /// <summary><c>hello</c> gzipped and then Brotli-compressed, for <c>Content-Encoding: gzip, br</c>.</summary>
    internal const string GzipThenBrotli = "0B0C801F8B080000000000000ACB48CDC9C9070086A610360500000003";

    private static readonly int[] ChunkSizes = [1, 7, 65536];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("gzip", Gzip, DisplayName = "gzip")]
    [DataRow("x-gzip", Gzip, DisplayName = "x-gzip")]
    [DataRow("GZIP", Gzip, DisplayName = "Coding compared without case")]
    [DataRow("gzip", ZLib, DisplayName = "gzip label on a zlib stream")]
    [DataRow("deflate", ZLib, DisplayName = "zlib-wrapped deflate")]
    [DataRow("deflate", RawDeflate, DisplayName = "raw deflate")]
    [DataRow("br", Brotli, DisplayName = "br")]
    [DataRow("zstd", "28B52FFD2005290000" + "68656C6C6F", DisplayName = "zstd")]
    [DataRow("ZSTD", "28B52FFD2005290000" + "68656C6C6F", DisplayName = "zstd compared without case")]
    [DataRow("gzip, br", GzipThenBrotli, DisplayName = "Stacked gzip, br")]
    [DataRow("identity, gzip,, \tbr", GzipThenBrotli, DisplayName = "identity and empty items skipped")]
    public async Task WriteAsync_EncodedBody_WritesTheDecodedBody(string contentEncoding, string encoded)
    {
        Diagnostics.Arrange("Content-Encoding", contentEncoding);
        Diagnostics.Arrange("encoded", encoded);
        foreach (int chunkSize in ChunkSizes)
        {
            MemoryStream output = await DecodeAsync([Header("Content-Encoding", contentEncoding)], Bytes(encoded), chunkSize);

            Diagnostics.Act($"decoded at chunk size {chunkSize}", Encoding.ASCII.GetString(output.ToArray()));
            Diagnostics.Assert($"decoded at chunk size {chunkSize}", "hello", Encoding.ASCII.GetString(output.ToArray()));
            Assert.AreEqual("hello", Encoding.ASCII.GetString(output.ToArray()), $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    public async Task WriteAsync_TwoContentEncodingHeaders_DecodeAsOneStackedList()
    {
        HttpResponseHeader[] headers = [Header("Content-Encoding", "gzip"), Header("Content-Type", "text/plain"), Header("content-encoding", "br")];
        Diagnostics.Arrange("headers", "Content-Encoding: gzip, Content-Type: text/plain, content-encoding: br");

        MemoryStream output = await DecodeAsync(headers, Bytes(GzipThenBrotli), 65536);

        Diagnostics.Act("decoded", Encoding.ASCII.GetString(output.ToArray()));
        Diagnostics.Assert("decoded", "hello", Encoding.ASCII.GetString(output.ToArray()));
        Assert.AreEqual("hello", Encoding.ASCII.GetString(output.ToArray()));
    }

    [TestMethod]
    public void For_NoCodingToDecode_ReturnsNull()
    {
        Diagnostics.Arrange("headers", "none; Content-Type: gzip; Content-Encoding: identity; Content-Encoding: ' , '");

        bool anyDecoder = HttpContentDecoder.For([]) is not null
            || HttpContentDecoder.For([Header("Content-Type", "gzip")]) is not null
            || HttpContentDecoder.For([Header("Content-Encoding", "identity")]) is not null
            || HttpContentDecoder.For([Header("Content-Encoding", " , ")]) is not null;

        Diagnostics.Act("any decoder returned", anyDecoder);
        Diagnostics.Assert("any decoder returned", false, anyDecoder);
        Assert.IsNull(HttpContentDecoder.For([]));
        Assert.IsNull(HttpContentDecoder.For([Header("Content-Type", "gzip")]));
        Assert.IsNull(HttpContentDecoder.For([Header("Content-Encoding", "identity")]));
        Assert.IsNull(HttpContentDecoder.For([Header("Content-Encoding", " , ")]));
    }

    /// <summary>
    /// curl's identity coding answers to <c>none</c> as well, so the body passes through
    /// (upstream test328, BL-1810).
    /// </summary>
    [TestMethod]
    [DataRow("none")]
    [DataRow("NONE, identity")]
    public void For_NoneCoding_ReturnsNull(string contentEncoding)
    {
        Diagnostics.Arrange("Content-Encoding", contentEncoding);

        HttpContentDecoder? decoder = HttpContentDecoder.For([Header("Content-Encoding", contentEncoding)]);

        Diagnostics.Act("decoder returned", decoder is not null);
        Diagnostics.Assert("decoder returned", false, decoder is not null);
        Assert.IsNull(decoder);
    }

    /// <summary>
    /// A <c>deflate</c> body without a zlib header is read as raw deflate, as curl does, and a
    /// first block zlib refuses at once fails with zlib's own text (upstream test223, BL-1810).
    /// </summary>
    [TestMethod]
    [DataRow("58 DA 18 49 82", "Error while processing content unencoding: invalid stored block lengths", DisplayName = "stored block lengths disagree")]
    [DataRow("07 00", "Error while processing content unencoding: invalid block type", DisplayName = "reserved block type")]
    public async Task WriteAsync_BrokenDeflateHeader_ThrowsExit61WithZlibText(string encodedHex, string expectedMessage)
    {
        using HttpContentDecoder decoder = HttpContentDecoder.For([Header("Content-Encoding", "deflate")])!;
        MemoryStream output = new();
        Diagnostics.Arrange("encoded", encodedHex);

        HttpTransferException thrown = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await decoder.WriteAsync(output, Bytes(encodedHex), CancellationToken.None));

        Diagnostics.Act("exit", $"{thrown.ExitCode}: {thrown.Message}");
        Diagnostics.Assert("message", expectedMessage, thrown.Message);
        Assert.AreEqual(CurlExitCode.BadContentEncoding, thrown.ExitCode);
        Assert.AreEqual(expectedMessage, thrown.Message);
        Assert.AreEqual(0L, output.Length);
    }

    /// <summary>
    /// A raw stored block is held until its length and complement have arrived, then decoded.
    /// </summary>
    [TestMethod]
    public async Task WriteAsync_RawStoredBlockByteAtATime_WritesItsContent()
    {
        using HttpContentDecoder decoder = HttpContentDecoder.For([Header("Content-Encoding", "deflate")])!;
        byte[] encoded = Bytes("01 02 00 FD FF 68 69");
        MemoryStream output = new();
        Diagnostics.Arrange("encoded", Convert.ToHexString(encoded));

        foreach (byte value in encoded)
        {
            await decoder.WriteAsync(output, new[] { value }, CancellationToken.None);
        }

        Diagnostics.Act("decoded", Convert.ToHexString(output.ToArray()));
        Diagnostics.Assert("decoded", "6869", Convert.ToHexString(output.ToArray()));
        Assert.AreEqual("6869", Convert.ToHexString(output.ToArray()));
    }

    /// <summary>
    /// Measured: <c>Content-Encoding: compress</c> gives
    /// <c>curl: (61) Unrecognized content encoding type</c>.
    /// </summary>
    [TestMethod]
    [DataRow("compress")]
    [DataRow("gzip, compress")]
    public async Task WriteAsync_UnrecognizedCoding_ThrowsExit61WithoutWriting(string contentEncoding)
    {
        using HttpContentDecoder decoder = HttpContentDecoder.For([Header("Content-Encoding", contentEncoding)])!;
        MemoryStream output = new();
        Diagnostics.Arrange("Content-Encoding", contentEncoding);

        HttpTransferException thrown = await Assert.ThrowsExactlyAsync<HttpTransferException>(
            async () => await decoder.WriteAsync(output, Bytes(HttpContentDecoderTests.Gzip), CancellationToken.None));

        Diagnostics.Act("exit", $"{thrown.ExitCode}: {thrown.Message}");
        Diagnostics.Assert("output length", 0L, output.Length);
        Assert.AreEqual(0L, output.Length);

        Assert.AreEqual(CurlExitCode.BadContentEncoding, thrown.ExitCode);
        Assert.AreEqual("Unrecognized content encoding type", thrown.Message);
    }

    /// <summary>
    /// Parses hexadecimal text, ignoring spaces, into bytes.
    /// </summary>
    /// <summary>
    /// Finish fails the first coding decoded whose stream did not end (curl 8.24.0 flushes its
    /// writers in order, BL-6838), is silent for a whole stacked body, and for an unrecognized
    /// coding, which fails on its first byte instead.
    /// </summary>
    [TestMethod]
    public async Task Finish_StackedCodings_FailsOnlyAnUnfinishedStream()
    {
        using HttpContentDecoder whole = HttpContentDecoder.For([Header("Content-Encoding", "gzip, br")])!;
        await whole.WriteAsync(new MemoryStream(), Bytes(GzipThenBrotli), CancellationToken.None);
        whole.Finish();

        using HttpContentDecoder cut = HttpContentDecoder.For([Header("Content-Encoding", "gzip, br")])!;
        await cut.WriteAsync(new MemoryStream(), Bytes(GzipThenBrotli)[..10], CancellationToken.None);
        HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(cut.Finish);
        Assert.AreEqual(HttpTransferMessages.BrotliStreamEndedBeforeCompletion, thrown.Message);
        Assert.AreEqual(CurlExitCode.BadContentEncoding, thrown.ExitCode);

        using HttpContentDecoder unrecognized = HttpContentDecoder.For([Header("Content-Encoding", "nonsense")])!;
        unrecognized.Finish();
    }

    internal static byte[] Bytes(string hex) => Convert.FromHexString(hex.Replace(" ", string.Empty, StringComparison.Ordinal));

    private static async Task<MemoryStream> DecodeAsync(HttpResponseHeader[] headers, byte[] encoded, int chunkSize)
    {
        using HttpContentDecoder decoder = HttpContentDecoder.For(headers)!;
        MemoryStream output = new();
        for (int offset = 0; offset < encoded.Length; offset += chunkSize)
        {
            await decoder.WriteAsync(output, encoded.AsMemory(offset, Math.Min(chunkSize, encoded.Length - offset)), CancellationToken.None);
        }

        return output;
    }

    private static HttpResponseHeader Header(string name, string value) => new(name, value);
}
