using System.IO.Compression;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

[TestClass]
public sealed class HttpRecordedContentTests
{
    [TestMethod]
    public async Task DecodeAsync_AGzipBody_WritesItDecoded_Ext337()
    {
        var (result, written) = await DecodeAsync("gzip", Gzip("hello recorded world"), null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hello recorded world", written);
        Assert.AreEqual(20, result.BytesTransferred);
    }

    [TestMethod]
    public async Task DecodeAsync_NoCoding_WritesTheBodyAsItIs()
    {
        var (result, written) = await DecodeAsync("identity", "plain"u8.ToArray(), null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("plain", written);
    }

    [TestMethod]
    [DataRow("gzip", "not gzip at all", null, CurlExitCode.BadContentEncoding)]
    [DataRow("unheard-of", "anything", null, CurlExitCode.BadContentEncoding)]
    public async Task DecodeAsync_ABodyThatDoesNotDecode_FailsAsALiveTransferDoes(string coding, string body, long? limit, CurlExitCode expected)
    {
        var (result, _) = await DecodeAsync(coding, Encoding.ASCII.GetBytes(body), limit);

        Assert.AreEqual(expected, result.ExitCode);
    }

    [TestMethod]
    public async Task DecodeAsync_MoreThanMaxFileSizeOnceDecoded_IsExit63()
    {
        var (result, written) = await DecodeAsync("gzip", Gzip(new string('a', 100)), 10);

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
        Assert.AreEqual(string.Empty, written);
    }

    private static async Task<(TransferResult Result, string Written)> DecodeAsync(string coding, byte[] body, long? limit)
    {
        using var output = new MemoryStream();
        var result = await HttpRecordedContent.DecodeAsync([new("content-encoding", coding)], body, output, limit, CancellationToken.None);
        return (result, Encoding.ASCII.GetString(output.ToArray()));
    }

    private static byte[] Gzip(string text)
    {
        using var coded = new MemoryStream();
        using (var gzip = new GZipStream(coded, CompressionLevel.Optimal, leaveOpen: true))
        {
            gzip.Write(Encoding.ASCII.GetBytes(text));
        }

        return coded.ToArray();
    }
}
