using System.Net;
using System.Security.Cryptography;
using Curl.Original.Protocol.Tftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>Pins STD-335 (BL-6489): <c>--crlf</c> reaches a TFTP upload, so 19 bytes go out as 21.</summary>
[TestClass]
public sealed class TftpUploadCrlfTests
{
    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 69);

    private static readonly IPEndPoint TransferEndPoint = new(IPAddress.Loopback, 50123);

    [TestMethod]
    [DataRow(true, "4eddda61", 21, DisplayName = "--crlf: 21 bytes")]
    [DataRow(false, "ea843c84", 19, DisplayName = "no --crlf: 19 bytes")]
    public async Task ExecuteAsync_LineFeedsWithAndWithoutCrlf_SendsTheBytesTheFindingExpects(bool crlf, string md5Prefix, int size)
    {
        var channel = new AcknowledgingDatagramChannel(ServerEndPoint, TransferEndPoint);

        var result = await new TftpProtocolHandler(new RecordingDatagramConnector(DatagramOpenResult.Opened(channel)))
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("tftp://h/dest.txt"),
                Output = new MemoryStream(),
                Upload = new MemoryStream("line1\nline2\r\nline3\n"u8.ToArray()),
                ConvertLineEndings = crlf,
            });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(size, result.BytesTransferred);
        Assert.AreEqual(size, result.Report!.UploadSize);
        Assert.HasCount(size, channel.Payload);
        Assert.StartsWith(md5Prefix, Convert.ToHexStringLower(MD5.HashData(channel.Payload.ToArray())));
    }
}
