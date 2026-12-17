using System.IO.Compression;
using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="HttpContentCodingDecoder" /> against curl 8.21.0 (mingw, Schannel) run
/// with <c>--compressed</c> against a loopback server that sent each body below (BL-177
/// Notes). Every body is fed in 1-byte, 7-byte and whole pieces and must decode the same.
/// </summary>
[TestClass]
public sealed class HttpContentCodingDecoderTests
{
    /// <summary><c>world</c> as gzip, as sent to curl after <c>hello</c> as a second member.</summary>
    private const string GzipWorld = "1F8B08000000000004002BCF2FCA4901004311773A05000000";

    /// <summary><c>hello zstd\n</c>, the content of <see cref="ZstdHelloFrame" />.</summary>
    private const string ZstdHello = "68656C6C6F207A7374640A";

    /// <summary>
    /// <c>hello zstd\n</c> as the 20-byte zstd frame sent to curl (BL-861 Notes): single
    /// segment, a 1-byte content size of 11, no checksum, one last raw block of 11 bytes.
    /// </summary>
    private const string ZstdHelloFrame = "28B52FFD200B590000" + ZstdHello;

    private static readonly int[] ChunkSizes = [1, 7, 65536];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    /// <summary>
    /// Measured: <c>00 01 02 …</c> as gzip gives <c>incorrect header check</c>, and
    /// <c>1F 8B 07</c> gives <c>unknown compression method</c>. A zlib header naming method 7
    /// (<c>77 09</c>) fails the same way, as zlib reports it. Corrupt data past a good header
    /// gives curl's generic exit 61 text (ADR-0031); corrupt Brotli gives <c>Brotli stream ended
    /// before completion</c> (measured with curl 8.24.0, Schannel build, GF-0152); raw deflate here is a dynamic block, since a reserved or broken stored first block gets zlib's own text (BL-1810).
    /// </summary>
    [TestMethod]
    [DataRow("gzip", "000102030405060708090A0B", "Error while processing content unencoding: incorrect header check", DisplayName = "gzip: not a gzip or zlib header")]
    [DataRow("gzip", "1F8B07000000", "Error while processing content unencoding: unknown compression method", DisplayName = "gzip: method 7")]
    [DataRow("gzip", "7709000000", "Error while processing content unencoding: unknown compression method", DisplayName = "gzip: zlib header with method 7")]
    [DataRow("deflate", "7709000000", "Error while processing content unencoding: unknown compression method", DisplayName = "deflate: zlib header with method 7")]
    [DataRow("gzip", "1F8B080000000000000AFFFFFFFF", "Error while processing content unencoding: invalid block type", DisplayName = "gzip: corrupt data")]
    [DataRow("deflate", "FDFFFFFF", "Error while processing content unencoding: too many length or distance symbols", DisplayName = "deflate: corrupt raw data")]
    [DataRow("br", "FFFFFFFF", "Brotli stream ended before completion", DisplayName = "br: corrupt data (curl 8.24.0, GF-0152)")]
    [DataRow("br", "009C05761B5D81A43C8BE9990683BF97203CABAA1E978FDF", "Brotli stream ended before completion", DisplayName = "br: upstream test315 body")]
    public void Decode_CorruptBody_ThrowsExit61WithTheMeasuredMessage(string coding, string encoded, string message)
    {
        Diagnostics.Arrange("coding", coding);
        Diagnostics.Arrange("encoded", encoded);
        foreach (int chunkSize in ChunkSizes)
        {
            HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(
                () => Decode(coding, HttpContentDecoderTests.Bytes(encoded), chunkSize));

            Diagnostics.Act($"exit at chunk size {chunkSize}", $"{thrown.ExitCode}: {thrown.Message}");
            Diagnostics.Assert($"message at chunk size {chunkSize}", message, thrown.Message);
            Assert.AreEqual(CurlExitCode.BadContentEncoding, thrown.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual(message, thrown.Message, $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// STD-208 (curl 8.22.0 Schannel and 8.18.0 OpenSSL): a raw deflate body sent as
    /// <c>deflate</c> that copies from further back than it decoded exits 61 with zlib's
    /// <c>invalid distance too far back</c>, and writes nothing of what it decoded in that read.
    /// </summary>
    [TestMethod]
    public void Decode_RawDeflateCopyingTooFarBack_ThrowsZLibTextAndHandsOutNothing()
    {
        byte[] encoded = HttpDeflateFaultFinderTests.TheThenCopyFromFiveBack();
        foreach (int chunkSize in ChunkSizes)
        {
            List<byte> decoded = [];

            HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(
                () => DecodeInto(decoded, "deflate", encoded, chunkSize));

            Diagnostics.Act($"exit at chunk size {chunkSize}", $"{thrown.ExitCode}: {thrown.Message}");
            Assert.AreEqual(CurlExitCode.BadContentEncoding, thrown.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual(HttpTransferMessages.InvalidDistanceTooFarBack, thrown.Message, $"Chunk size {chunkSize}");
        }

        List<byte> whole = [];
        Assert.ThrowsExactly<HttpTransferException>(() => DecodeInto(whole, "deflate", encoded, encoded.Length));
        Assert.IsEmpty(whole);
    }

    /// <summary>
    /// STD-208: a zlib <c>deflate</c> body whose first read decodes <c>The </c> and whose next
    /// copies too far back writes <c>The </c>, then exits 61 with zlib's text: once bytes are
    /// written curl does not read the body again as raw deflate.
    /// </summary>
    [TestMethod]
    public void Decode_ZLibCopyingTooFarBackInALaterRead_HandsOutTheFirstReadThenThrowsZLibText()
    {
        byte[] encoded = [0x78, 0x01, .. HttpDeflateFaultFinderTests.TheThenCopyFromFiveBack()];
        List<byte> decoded = [];
        using HttpContentCodingDecoder decoder = new(HttpContentCoding.Deflate);

        decoded.AddRange(decoder.Decode(encoded.AsMemory(0, 7)).SelectMany(piece => piece.ToArray()));
        HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(
            () => decoded.AddRange(decoder.Decode(encoded.AsMemory(7)).SelectMany(piece => piece.ToArray())));

        Assert.AreEqual("The ", Encoding.ASCII.GetString([.. decoded]));
        Assert.AreEqual(HttpTransferMessages.InvalidDistanceTooFarBack, thrown.Message);
    }

    /// <summary>
    /// Measured: the first 15 bytes of the gzip body alone make curl write <c>hell</c> and
    /// exit 0 (curl 8.21.0; 8.24.0 then fails it, see <see cref="Finish_BodyEndedBeforeItsStream_ThrowsExit61NamingTheCoding" />).
    /// </summary>
    [TestMethod]
    public void Decode_TruncatedGzip_DecodesWhatArrivedWithoutFailing()
    {
        Diagnostics.Arrange("encoded", "the first 15 bytes of the gzip hello");
        foreach (int chunkSize in ChunkSizes)
        {
            byte[] decoded = Decode("gzip", HttpContentDecoderTests.Bytes(HttpContentDecoderTests.Gzip)[..15], chunkSize);

            Diagnostics.Act($"decoded at chunk size {chunkSize}", Encoding.ASCII.GetString(decoded));
            Diagnostics.Assert($"decoded at chunk size {chunkSize}", "hell", Encoding.ASCII.GetString(decoded));
            Assert.AreEqual("hell", Encoding.ASCII.GetString(decoded), $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured (BL-281 Notes): with <c>41 42</c> after the end of a gzip, zlib or Brotli
    /// stream curl writes <c>hello</c> and exits 23 with
    /// <c>Failed writing received data to disk/application</c>; curl 8.22.0 says the same for a
    /// lone <c>1F</c> after a gzip member (BL-2169 Notes), and so for <c>1F 41</c>, which is not
    /// a gzip member's start.
    /// </summary>
    [TestMethod]
    [DataRow("gzip", HttpContentDecoderTests.Gzip + "4142", DisplayName = "gzip, then 41 42")]
    [DataRow("gzip", HttpContentDecoderTests.Gzip + "1F", DisplayName = "gzip, then 1F")]
    [DataRow("gzip", HttpContentDecoderTests.Gzip + "1F41", DisplayName = "gzip, then 1F 41")]
    [DataRow("gzip", HttpContentDecoderTests.ZLib + "4142", DisplayName = "gzip label on a zlib stream, then 41 42")]
    [DataRow("deflate", HttpContentDecoderTests.ZLib + "4142", DisplayName = "zlib, then 41 42")]
    [DataRow("br", HttpContentDecoderTests.Brotli + "4142", DisplayName = "br, then 41 42")]
    public void Decode_BytesAfterTheEndOfTheStream_DecodesTheStreamThenThrowsExit23(string coding, string encoded)
    {
        Diagnostics.Arrange("coding", coding);
        Diagnostics.Arrange("encoded", encoded);
        foreach (int chunkSize in ChunkSizes)
        {
            List<byte> decoded = [];

            HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(
                () => DecodeInto(decoded, coding, HttpContentDecoderTests.Bytes(encoded), chunkSize));

            Diagnostics.Act($"decoded at chunk size {chunkSize}", Encoding.ASCII.GetString([.. decoded]));
            Diagnostics.Assert($"exit at chunk size {chunkSize}", CurlExitCode.WriteError, thrown.ExitCode);
            Assert.AreEqual("hello", Encoding.ASCII.GetString([.. decoded]), $"Chunk size {chunkSize}");
            Assert.AreEqual(CurlExitCode.WriteError, thrown.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual("Failed writing received data to disk/application", thrown.Message, $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured with curl 8.22.0 (upstream test2305, BL-2169 Notes): a gzip member followed in
    /// the same read by a second member, or by just its magic bytes <c>1F 8B</c>, makes curl
    /// write the first member's content and exit 23 with
    /// <c>Multi-member gzip response not supported</c>.
    /// </summary>
    [TestMethod]
    [DataRow(HttpContentDecoderTests.Gzip + GzipWorld, DisplayName = "gzip, then a second gzip member")]
    [DataRow(HttpContentDecoderTests.Gzip + "1F8B", DisplayName = "gzip, then 1F 8B")]
    public void Decode_SecondGzipMemberInTheSameRead_DecodesTheFirstThenThrowsExit23MultiMember(string encoded)
    {
        Diagnostics.Arrange("encoded", encoded);
        List<byte> decoded = [];

        HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(
            () => DecodeInto(decoded, "gzip", HttpContentDecoderTests.Bytes(encoded), 65536));

        Diagnostics.Act("decoded", Encoding.ASCII.GetString([.. decoded]));
        Diagnostics.Assert("message", "Multi-member gzip response not supported", thrown.Message);
        Assert.AreEqual("hello", Encoding.ASCII.GetString([.. decoded]));
        Assert.AreEqual(CurlExitCode.WriteError, thrown.ExitCode);
        Assert.AreEqual("Multi-member gzip response not supported", thrown.Message);
    }

    /// <summary>
    /// Measured (BL-281 Notes): raw deflate with <c>41 42</c> after its end writes
    /// <c>hello</c> and exits 0; curl drops what follows a raw deflate stream.
    /// </summary>
    [TestMethod]
    public void Decode_BytesAfterTheEndOfARawDeflateStream_AreDropped()
    {
        Diagnostics.Arrange("encoded", HttpContentDecoderTests.RawDeflate + "4142");
        foreach (int chunkSize in ChunkSizes)
        {
            byte[] decoded = Decode("deflate", HttpContentDecoderTests.Bytes(HttpContentDecoderTests.RawDeflate + "4142"), chunkSize);

            Diagnostics.Act($"decoded at chunk size {chunkSize}", Encoding.ASCII.GetString(decoded));
            Diagnostics.Assert($"decoded at chunk size {chunkSize}", "hello", Encoding.ASCII.GetString(decoded));
            Assert.AreEqual("hello", Encoding.ASCII.GetString(decoded), $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    [DataRow("gzip")]
    [DataRow("deflate")]
    [DataRow("br")]
    public void Decode_LargeBodyThenOneByte_ThrowsExit23AfterTheWholeBody(string coding)
    {
        byte[] body = [.. Enumerable.Range(0, 100000).Select(index => (byte)(index * index % 251))];
        Diagnostics.Arrange("coding", coding);
        Diagnostics.Arrange("body length", body.Length);
        foreach (int chunkSize in ChunkSizes)
        {
            List<byte> decoded = [];

            HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(
                () => DecodeInto(decoded, coding, [.. Encode(coding, body), 0x41], chunkSize));

            Diagnostics.Act($"decoded length at chunk size {chunkSize}", decoded.Count);
            Diagnostics.Diff($"decoded at chunk size {chunkSize}", body, [.. decoded]);
            CollectionAssert.AreEqual(body, decoded, $"Chunk size {chunkSize}");
            Assert.AreEqual(CurlExitCode.WriteError, thrown.ExitCode, $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    [DataRow("gzip")]
    [DataRow("deflate")]
    [DataRow("br")]
    public void Decode_LargeBodyThatEndsWithItsStream_DecodesWithoutFailing(string coding)
    {
        byte[] body = [.. Enumerable.Range(0, 100000).Select(index => (byte)(index * index % 251))];
        Diagnostics.Arrange("coding", coding);
        Diagnostics.Arrange("body length", body.Length);
        foreach (int chunkSize in ChunkSizes)
        {
            byte[] decoded = Decode(coding, Encode(coding, body), chunkSize);

            Diagnostics.Act($"decoded length at chunk size {chunkSize}", decoded.Length);
            Diagnostics.Diff($"decoded at chunk size {chunkSize}", body, decoded);
            CollectionAssert.AreEqual(body, decoded, $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    [DataRow("gzip", "1F", DisplayName = "gzip: one byte")]
    [DataRow("gzip", "1F8B", DisplayName = "gzip: two bytes of gzip header")]
    [DataRow("deflate", "78", DisplayName = "deflate: one byte")]
    public void Decode_TooFewBytesToTellTheFormat_DecodesNothing(string coding, string encoded)
    {
        Diagnostics.Arrange("coding", coding);
        Diagnostics.Arrange("encoded", encoded);

        byte[] decoded = Decode(coding, HttpContentDecoderTests.Bytes(encoded), 1);

        Diagnostics.Act("decoded length", decoded.Length);
        Diagnostics.Assert("decoded length", 0, decoded.Length);
        Assert.IsEmpty(decoded);
    }

    [TestMethod]
    [DataRow("gzip")]
    [DataRow("deflate")]
    [DataRow("br")]
    public void Decode_LargeBody_ReturnsPiecesOfAtMostTheOutputSize(string coding)
    {
        byte[] body = [.. Enumerable.Range(0, 40000).Select(index => (byte)(index % 251))];
        HttpContentCodingDecoder decoder = new(CodingOf(coding));
        Diagnostics.Arrange("coding", coding);
        Diagnostics.Arrange("body length", body.Length);

        int[] sizes = [.. decoder.Decode(Encode(coding, body)).Select(piece => piece.Length)];

        Diagnostics.Act("piece sizes", string.Join(", ", sizes));
        Diagnostics.Assert("largest piece and total", "16384, 40000", $"{sizes.Max()}, {sizes.Sum()}");
        Assert.AreEqual(HttpContentCodingDecoder.OutputSize, sizes.Max());
        Assert.AreEqual(body.Length, sizes.Sum());
        CollectionAssert.AreEqual(body, Decode(coding, Encode(coding, body), 65536));
    }

    /// <summary>
    /// Measured (BL-861 Notes): a 20-byte zstd frame of <c>hello zstd\n</c> writes it, exit 0.
    /// </summary>
    [TestMethod]
    public void Decode_ZstdFrame_WritesItsContent()
    {
        Diagnostics.Arrange("encoded", ZstdHelloFrame);
        foreach (int chunkSize in ChunkSizes)
        {
            byte[] decoded = Decode("zstd", HttpContentDecoderTests.Bytes(ZstdHelloFrame), chunkSize);

            Diagnostics.Bytes($"decoded at chunk size {chunkSize}", decoded);
            Diagnostics.Act($"decoded length at chunk size {chunkSize}", decoded.Length);
            Diagnostics.Diff($"decoded at chunk size {chunkSize}", "hello zstd\n"u8, decoded);
            Assert.AreEqual("hello zstd\n", Encoding.ASCII.GetString(decoded), $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured (BL-861 Notes): two concatenated frames write both contents, exit 0.
    /// </summary>
    [TestMethod]
    public void Decode_TwoConcatenatedZstdFrames_WritesBothContents()
    {
        Diagnostics.Arrange("encoded", ZstdHelloFrame + ZstdHelloFrame);
        foreach (int chunkSize in ChunkSizes)
        {
            byte[] decoded = Decode("zstd", HttpContentDecoderTests.Bytes(ZstdHelloFrame + ZstdHelloFrame), chunkSize);

            Diagnostics.Act($"decoded length at chunk size {chunkSize}", decoded.Length);
            Diagnostics.Diff($"decoded at chunk size {chunkSize}", "hello zstd\nhello zstd\n"u8, decoded);
            Assert.AreEqual("hello zstd\nhello zstd\n", Encoding.ASCII.GetString(decoded), $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured (BL-861 Notes): the frame's first 15 bytes write <c>hello </c>, what its raw
    /// block gave, and exit 0 (curl 8.21.0; 8.24.0 then fails it, see <see cref="Finish_BodyEndedBeforeItsStream_ThrowsExit61NamingTheCoding" />).
    /// </summary>
    [TestMethod]
    public void Decode_TruncatedZstdFrame_WritesWhatArrivedWithoutFailing()
    {
        Diagnostics.Arrange("encoded", "the first 15 bytes of the zstd hello frame");
        foreach (int chunkSize in ChunkSizes)
        {
            byte[] decoded = Decode("zstd", HttpContentDecoderTests.Bytes(ZstdHelloFrame)[..15], chunkSize);

            Diagnostics.Act($"decoded at chunk size {chunkSize}", Encoding.ASCII.GetString(decoded));
            Diagnostics.Assert($"decoded at chunk size {chunkSize}", "hello ", Encoding.ASCII.GetString(decoded));
            Assert.AreEqual("hello ", Encoding.ASCII.GetString(decoded), $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured (BL-861 Notes): a bad magic number and a reserved block type each write
    /// nothing and exit 61 with <c>Unrecognized or bad HTTP Content or Transfer-Encoding</c>.
    /// </summary>
    [TestMethod]
    [DataRow("29B52FFD200B590000" + ZstdHello, DisplayName = "zstd: bad magic number")]
    [DataRow("28B52FFD200B5F0000" + ZstdHello, DisplayName = "zstd: reserved block type")]
    public void Decode_CorruptZstdBody_ThrowsExit61WithoutWriting(string encoded)
    {
        Diagnostics.Arrange("encoded", encoded);
        foreach (int chunkSize in ChunkSizes)
        {
            List<byte> decoded = [];

            HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(
                () => DecodeInto(decoded, "zstd", HttpContentDecoderTests.Bytes(encoded), chunkSize));

            Diagnostics.Act($"exit at chunk size {chunkSize}", $"{thrown.ExitCode}: {thrown.Message}");
            Diagnostics.Assert($"decoded length at chunk size {chunkSize}", 0, decoded.Count);
            Assert.IsEmpty(decoded, $"Chunk size {chunkSize}");
            Assert.AreEqual(CurlExitCode.BadContentEncoding, thrown.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual("Unrecognized or bad HTTP Content or Transfer-Encoding", thrown.Message, $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured (BL-861 Notes): <c>junk</c> or four zero bytes after the last frame write the
    /// frame's content and then exit 61 - not gzip and Brotli's exit 23 - because libzstd
    /// reads them as the next frame's magic number and rejects it.
    /// </summary>
    [TestMethod]
    [DataRow(ZstdHelloFrame + "6A756E6B", DisplayName = "zstd, then junk")]
    [DataRow(ZstdHelloFrame + "00000000", DisplayName = "zstd, then four zero bytes")]
    public void Decode_BytesAfterTheLastZstdFrame_WritesTheFrameThenThrowsExit61(string encoded)
    {
        Diagnostics.Arrange("encoded", encoded);
        foreach (int chunkSize in ChunkSizes)
        {
            List<byte> decoded = [];

            HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(
                () => DecodeInto(decoded, "zstd", HttpContentDecoderTests.Bytes(encoded), chunkSize));

            Diagnostics.Act($"exit at chunk size {chunkSize}", $"{thrown.ExitCode}: {thrown.Message}");
            Diagnostics.Diff($"decoded at chunk size {chunkSize}", "hello zstd\n"u8, [.. decoded]);
            Assert.AreEqual("hello zstd\n", Encoding.ASCII.GetString([.. decoded]), $"Chunk size {chunkSize}");
            Assert.AreEqual(CurlExitCode.BadContentEncoding, thrown.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual("Unrecognized or bad HTTP Content or Transfer-Encoding", thrown.Message, $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// A 40000-byte RLE block comes out in pieces of at most the output size, however its
    /// frame arrives.
    /// </summary>
    [TestMethod]
    public void Decode_LargeZstdBlock_ReturnsPiecesOfAtMostTheOutputSize()
    {
        // Window descriptor 0x30 (64 KiB), then a last RLE block of 40000 bytes of 'A'.
        byte[] encoded = HttpContentDecoderTests.Bytes("28B52FFD0030" + "03E204" + "41");
        using HttpContentCodingDecoder decoder = new(HttpContentCoding.Zstandard);
        Diagnostics.Bytes("encoded", encoded);
        Diagnostics.Arrange("frame", "a last RLE block of 40000 bytes of 'A'");

        int[] sizes = [.. decoder.Decode(encoded).Select(piece => piece.Length)];

        Diagnostics.Act("piece sizes", string.Join(", ", sizes));
        Diagnostics.Assert("piece sizes", "16384, 16384, 7232", string.Join(", ", sizes));
        CollectionAssert.AreEqual(new[] { 16384, 16384, 7232 }, sizes);
        foreach (int chunkSize in ChunkSizes)
        {
            CollectionAssert.AreEqual(Enumerable.Repeat((byte)'A', 40000).ToArray(), Decode("zstd", encoded, chunkSize), $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// Measured with curl 8.24.0 (upstream test4271, test4272, test4273): a body that ends
    /// after some encoded bytes arrived and before its stream finished is exit 61, naming its
    /// coding, whatever the bytes are and however they were split (BL-6838).
    /// </summary>
    [TestMethod]
    [DataRow("br", "414141", HttpTransferMessages.BrotliStreamEndedBeforeCompletion, DisplayName = "br: AAA")]
    [DataRow("br", "0B0280", HttpTransferMessages.BrotliStreamEndedBeforeCompletion, DisplayName = "br: the head of hello")]
    [DataRow("gzip", "41", HttpTransferMessages.GzipStreamEndedBeforeCompletion, DisplayName = "gzip: one byte held")]
    [DataRow("gzip", "1F8B080000000000000ACB48CDC9C907", HttpTransferMessages.GzipStreamEndedBeforeCompletion, DisplayName = "gzip: no trailer")]
    [DataRow("gzip", "1F8B080000000000000ACB48CDC9C9070086A6103605", HttpTransferMessages.GzipStreamEndedBeforeCompletion, DisplayName = "gzip: half a trailer")]
    [DataRow("deflate", "41414141", HttpTransferMessages.DeflateStreamEndedBeforeCompletion, DisplayName = "deflate: AAAA")]
    [DataRow("deflate", "789CCB48CDC9C9", HttpTransferMessages.DeflateStreamEndedBeforeCompletion, DisplayName = "deflate: zlib stream cut")]
    [DataRow("deflate", "CB48CD", HttpTransferMessages.DeflateStreamEndedBeforeCompletion, DisplayName = "deflate: raw stream cut")]
    [DataRow("zstd", "28B52FFD200B590000" + "68656C6C6F", HttpTransferMessages.ZstdStreamEndedBeforeCompletion, DisplayName = "zstd: hello, cut")]
    [DataRow("zstd", ZstdHelloFrame + "28B52F", HttpTransferMessages.ZstdStreamEndedBeforeCompletion, DisplayName = "zstd: a second frame begun")]
    public void Finish_BodyEndedBeforeItsStream_ThrowsExit61NamingTheCoding(string coding, string encoded, string message)
    {
        Diagnostics.Arrange("coding", coding);
        Diagnostics.Arrange("encoded", encoded);
        foreach (int chunkSize in ChunkSizes)
        {
            HttpTransferException thrown = Assert.ThrowsExactly<HttpTransferException>(
                () => DecodeAndFinish(coding, HttpContentDecoderTests.Bytes(encoded), chunkSize));

            Diagnostics.Assert($"message at chunk size {chunkSize}", message, thrown.Message);
            Assert.AreEqual(CurlExitCode.BadContentEncoding, thrown.ExitCode, $"Chunk size {chunkSize}");
            Assert.AreEqual(message, thrown.Message, $"Chunk size {chunkSize}");
        }
    }

    /// <summary>
    /// A body whose stream finished, and one that had no bytes at all, end without error
    /// (an empty body stays exit 0, BL-6838).
    /// </summary>
    [TestMethod]
    [DataRow("gzip", HttpContentDecoderTests.Gzip, DisplayName = "gzip")]
    [DataRow("deflate", HttpContentDecoderTests.ZLib, DisplayName = "zlib")]
    [DataRow("deflate", HttpContentDecoderTests.RawDeflate, DisplayName = "raw deflate")]
    [DataRow("br", HttpContentDecoderTests.Brotli, DisplayName = "br")]
    [DataRow("zstd", ZstdHelloFrame, DisplayName = "zstd")]
    [DataRow("zstd", ZstdHelloFrame + ZstdHelloFrame, DisplayName = "zstd, two frames")]
    [DataRow("gzip", "", DisplayName = "gzip: no bytes")]
    [DataRow("deflate", "", DisplayName = "deflate: no bytes")]
    [DataRow("br", "", DisplayName = "br: no bytes")]
    [DataRow("zstd", "", DisplayName = "zstd: no bytes")]
    public void Finish_BodyWhoseStreamFinishedOrWithNoBytes_Succeeds(string coding, string encoded)
    {
        Diagnostics.Arrange("coding", coding);
        foreach (int chunkSize in ChunkSizes)
        {
            DecodeAndFinish(coding, HttpContentDecoderTests.Bytes(encoded), chunkSize);
        }
    }

    private static void DecodeAndFinish(string coding, byte[] encoded, int chunkSize)
    {
        using HttpContentCodingDecoder decoder = new(CodingOf(coding));
        for (int offset = 0; offset < encoded.Length; offset += chunkSize)
        {
            foreach (ReadOnlyMemory<byte> piece in decoder.Decode(encoded.AsMemory(offset, Math.Min(chunkSize, encoded.Length - offset))))
            {
                _ = piece.Length;
            }
        }

        decoder.Finish();
    }

    private static byte[] Decode(string coding, byte[] encoded, int chunkSize)
    {
        List<byte> decoded = [];
        DecodeInto(decoded, coding, encoded, chunkSize);
        return [.. decoded];
    }

    private static void DecodeInto(List<byte> decoded, string coding, byte[] encoded, int chunkSize)
    {
        using HttpContentCodingDecoder decoder = new(CodingOf(coding));
        for (int offset = 0; offset < encoded.Length; offset += chunkSize)
        {
            foreach (ReadOnlyMemory<byte> piece in decoder.Decode(encoded.AsMemory(offset, Math.Min(chunkSize, encoded.Length - offset))))
            {
                decoded.AddRange(piece.ToArray());
            }
        }
    }

    private static HttpContentCoding CodingOf(string coding) => coding switch
    {
        "gzip" => HttpContentCoding.Gzip,
        "deflate" => HttpContentCoding.Deflate,
        "zstd" => HttpContentCoding.Zstandard,
        _ => HttpContentCoding.Brotli,
    };

    private static byte[] Encode(string coding, byte[] body)
    {
        MemoryStream encoded = new();
        using (Stream compressor = coding switch
        {
            "gzip" => new GZipStream(encoded, CompressionLevel.Optimal),
            "deflate" => new ZLibStream(encoded, CompressionLevel.Optimal),
            _ => new BrotliStream(encoded, CompressionLevel.Optimal),
        })
        {
            compressor.Write(body);
        }

        return encoded.ToArray();
    }
}
