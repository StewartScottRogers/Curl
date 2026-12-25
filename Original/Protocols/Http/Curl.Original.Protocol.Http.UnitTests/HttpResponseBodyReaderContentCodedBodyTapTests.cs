using System.Text;
using Curl.Original.Protocol.Http.Fakes;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="HttpResponseBodyReader.ContentCodedBodyTap" />: the stream is given every content-coded body byte
/// as the server encoded it, before the decoder, for the digest extensions (RFC 9530).
/// </summary>
[TestClass]
public sealed class HttpResponseBodyReaderContentCodedBodyTapTests
{
    [TestMethod]
    [DataRow(1)]
    [DataRow(7)]
    [DataRow(65536)]
    public async Task CopyAsync_ContentCodedBodyWithATap_GivesTheTapTheEncodedBytesAndTheOutputTheDecodedOnes(int chunkSize)
    {
        byte[] gzip = HttpContentDecoderTests.Bytes(HttpContentDecoderTests.Gzip);
        MemoryStream tap = new();

        FailingWriteStream output = await CopyAsync(gzip, tap, chunkSize, decodeContent: true);

        CollectionAssert.AreEqual(gzip, tap.ToArray());
        Assert.AreEqual("hello", Encoding.Latin1.GetString(output.ToArray()));
    }

    [TestMethod]
    public async Task CopyAsync_ContentCodedBodyNotDecoded_GivesTheTapNothing()
    {
        byte[] gzip = HttpContentDecoderTests.Bytes(HttpContentDecoderTests.Gzip);
        MemoryStream tap = new();

        FailingWriteStream output = await CopyAsync(gzip, tap, 65536, decodeContent: false);

        Assert.AreEqual(0, tap.Length);
        CollectionAssert.AreEqual(gzip, output.ToArray());
    }

    [TestMethod]
    public async Task CopyAsync_ContentCodedBodyWithoutATap_DecodesAsBefore()
    {
        FailingWriteStream output = await CopyAsync(HttpContentDecoderTests.Bytes(HttpContentDecoderTests.Gzip), null, 65536, decodeContent: true);

        Assert.AreEqual("hello", Encoding.Latin1.GetString(output.ToArray()));
    }

    private static async Task<FailingWriteStream> CopyAsync(byte[] gzip, Stream? tap, int chunkSize, bool decodeContent)
    {
        byte[] response = [.. Encoding.Latin1.GetBytes($"HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\nContent-Length: {gzip.Length}\r\n\r\n"), .. gzip];
        ScriptedConnection connection = new(response, chunkSize);
        HttpResponseHead head = await new HttpResponseHeadReader(connection).ReadAsync(CancellationToken.None);
        FailingWriteStream output = new();
        await new HttpResponseBodyReader(connection) { ContentCodedBodyTap = tap }.CopyAsync(head, false, output, decodeContent, false, CancellationToken.None);
        return output;
    }
}
