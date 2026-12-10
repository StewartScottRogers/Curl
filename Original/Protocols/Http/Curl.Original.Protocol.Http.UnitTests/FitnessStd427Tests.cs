using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-427 (BL-6651): a header value of 102400 bytes that travels as 64000 Huffman bytes
/// passes nghttp2's 65536-byte limit on the encoded string, and curl 8.23.0 then refuses the header line itself
/// (exit 56, <c>Error receiving HTTP2 header: 100(A value or data field grew larger than allowed)</c>) after
/// writing the status line, where Curl failed with exit 100.
/// </summary>
[TestClass]
public sealed class FitnessStd427Tests
{
    private const string Request = "GET /x HTTP/1.1\r\nHost: h\r\n\r\n";
    private const int DecodedValueLength = 100 * 1024;
    private const int FrameSize = 16384;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ReadAsync_HuffmanHeaderValueOf102400DecodedBytes_GivesTheStatusLineThenFailsWithExit56AndCurlsHeaderText()
    {
        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 1 :status 200 and x-big of 102400 'a' as 64000 Huffman bytes, in HEADERS and CONTINUATION frames");
        Http2Session session = new(new ScriptedConnection(SettingsThenHeaderBlock(HugeHuffmanBlock()), 65536));
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);
        StringBuilder head = new();
        byte[] buffer = new byte[256];

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(async () =>
        {
            int count;
            while ((count = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
            {
                head.Append(Encoding.Latin1.GetString(buffer, 0, count));
            }
        });

        Diagnostics.Act("failure", $"{(int)failure.ExitCode}: {failure.Message}");
        Diagnostics.Act("head before the failure", head.ToString());
        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.AreEqual("Error receiving HTTP2 header: 100(A value or data field grew larger than allowed)", failure.Message);
        Assert.AreEqual("HTTP/2 200 \r\n", head.ToString());
    }

    [TestMethod]
    public void IndexOfOversizedLine_FieldsOfWhichOnlyTheLastLineReaches102400Bytes_GivesItsIndex()
    {
        HeaderField[] fields =
        [
            new(":status", "200"),
            new(":x", new string('a', DecodedValueLength)),
            new("bad name", new string('a', DecodedValueLength)),
            new("x-ok", new string('a', 1000)),
            new("x-edge", new string('a', DecodedValueLength - "x-edge".Length - 4 - 1)),
            new("x-big", new string('a', DecodedValueLength - "x-big".Length - 4)),
        ];

        int index = Http2ResponseHead.IndexOfOversizedLine(fields);

        Diagnostics.Act("index", index.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.AreEqual(5, index);
    }

    [TestMethod]
    public void IndexOfOversizedLine_NoFieldTooLarge_GivesMinusOne()
    {
        Assert.AreEqual(-1, Http2ResponseHead.IndexOfOversizedLine([new(":status", "200"), new("x-a", "b")]));
    }

    private static byte[] HugeHuffmanBlock()
    {
        // 'a' is the 5-bit Huffman code 00011, so eight of them are the five bytes 18 C6 31 8C 63.
        byte[] eightLetters = [0x18, 0xC6, 0x31, 0x8C, 0x63];
        int encodedLength = DecodedValueLength / 8 * eightLetters.Length;
        List<byte> block = [0x88, 0x00, 0x01, (byte)'x', 0xFF];
        int remainder = encodedLength - 127;
        while (remainder >= 0x80)
        {
            block.Add((byte)((remainder & 0x7F) | 0x80));
            remainder >>= 7;
        }

        block.Add((byte)remainder);
        for (int group = 0; group < DecodedValueLength / 8; group++)
        {
            block.AddRange(eightLetters);
        }

        return block.ToArray();
    }

    private static byte[] SettingsThenHeaderBlock(byte[] block)
    {
        List<byte> scripted = [.. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([]))];
        for (int offset = 0; offset < block.Length; offset += FrameSize)
        {
            ReadOnlyMemory<byte> fragment = block.AsMemory(offset, Math.Min(FrameSize, block.Length - offset));
            bool isLast = offset + FrameSize >= block.Length;
            Http2Frame frame = offset == 0
                ? Http2FrameFactory.CreateHeaders(1, fragment, isEndStream: true, isEndHeaders: isLast)
                : Http2FrameFactory.CreateContinuation(1, fragment, isLast);
            scripted.AddRange(Http2FrameCodec.Serialize(frame));
        }

        return [.. scripted];
    }
}
