using System.Net;
using System.Text;
using Curl.Original.Protocol.Tftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Pins STD-576: a failed <c>tftp://</c> transfer still reports the bytes it moved as
/// <c>%{size_download}</c> or <c>%{size_upload}</c>, as curl 8.24.0 does.
/// </summary>
[TestClass]
public sealed class TftpFailureSizeReportTests
{
    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 69);

    private static readonly IPEndPoint TransferEndPoint = new(IPAddress.Loopback, 50123);

    private static readonly byte[] AccessError = [0, 5, 0, 2, 0];

    [TestMethod]
    public async Task ExecuteAsync_DownloadFailingAfterAFullBlock_ReportsItsBytesAsDownloadSize()
    {
        var result = await RunAsync(upload: null, [0, 3, 0, 1, .. new byte[512]], AccessError);

        Assert.AreEqual(CurlExitCode.TftpPerm, result.ExitCode);
        Assert.AreEqual(512, result.Report!.DownloadSize);
        Assert.AreEqual(0, result.Report.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadFailingAfterAFullBlock_ReportsItsBytesAsUploadSize()
    {
        var result = await RunAsync(new MemoryStream(new byte[600]), [0, 4, 0, 0], AccessError);

        Assert.AreEqual(CurlExitCode.TftpPerm, result.ExitCode);
        Assert.AreEqual(512, result.Report!.UploadSize);
        Assert.AreEqual(0, result.Report.DownloadSize);
    }

    /// <summary>curl 8.24.0 sends <c>tsize</c> as the length before <c>--crlf</c> converts it: 4, then 6 bytes of data.</summary>
    [TestMethod]
    public async Task ExecuteAsync_CrlfUpload_SendsTsizeOfTheUnconvertedLengthAndTheConvertedBytes()
    {
        var channel = new PausingDatagramChannel(
            ServerEndPoint, new ManualTimeProvider(), [([0, 4, 0, 0], TransferEndPoint), ([0, 4, 0, 1], TransferEndPoint)]);

        var result = await new TftpProtocolHandler(new RecordingDatagramConnector(DatagramOpenResult.Opened(channel)))
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("tftp://h/f"),
                Output = new MemoryStream(),
                Upload = new MemoryStream("a\nb\n"u8.ToArray()),
                ConvertLineEndings = true,
            });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.Contains(Encoding.ASCII.GetString(channel.Sent[0]), "\0tsize\04\0");
        CollectionAssert.AreEqual("a\r\nb\r\n"u8.ToArray(), channel.Sent[1][4..]);
    }

    private static async Task<TransferResult> RunAsync(Stream? upload, params byte[][] replies)
    {
        var channel = new PausingDatagramChannel(
            ServerEndPoint, new ManualTimeProvider(), [.. replies.Select(reply => ((byte[]?)reply, (EndPoint)TransferEndPoint))]);

        return await new TftpProtocolHandler(new RecordingDatagramConnector(DatagramOpenResult.Opened(channel)))
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("tftp://h/f"),
                Output = new MemoryStream(),
                Upload = upload,
                TftpNoOptions = true,
            });
    }
}
