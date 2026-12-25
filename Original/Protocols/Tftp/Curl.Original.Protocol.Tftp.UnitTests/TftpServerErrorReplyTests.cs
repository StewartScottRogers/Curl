using System.Net;
using Curl.Original.Protocol.Tftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Pins what is sent back after the server's ERROR packet, as curl 8.24.0 was measured on
/// 2026-12-23 (BL-7133) with <c>Record-CurlExchange.ps1 -Tftp</c>: once the transfer has
/// started, a four-byte ERROR whose error-code field is the last block acknowledged
/// (download) or sent (upload); as the first reply, nothing.
/// </summary>
[TestClass]
public sealed class TftpServerErrorReplyTests
{
    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 69);

    private static readonly IPEndPoint TransferEndPoint = new(IPAddress.Loopback, 50123);

    private static readonly byte[] ServerError = [0, 5, 0, 1, (byte)'n', (byte)'o', 0];

    [TestMethod]
    public async Task ExecuteAsync_ErrorAfterDownloadBlockOne_SendsErrorWithBlockOneToTheTransferEndPoint()
    {
        var channel = Channel([0, 3, 0, 1, .. new byte[512]], ServerError);

        var result = await Run(channel, upload: null);

        Assert.AreEqual(CurlExitCode.TftpNotFound, result.ExitCode);
        Assert.HasCount(3, channel.Sent);
        CollectionAssert.AreEqual(new byte[] { 0, 5, 0, 1 }, channel.Sent[2].Datagram);
        Assert.AreEqual(TransferEndPoint, channel.Sent[2].Destination);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorAfterDownloadOptionAcknowledgement_SendsErrorWithBlockZero()
    {
        var channel = Channel([0, 6, .. "blksize\0512\0"u8], ServerError);

        var result = await Run(channel, upload: null);

        Assert.AreEqual(CurlExitCode.TftpNotFound, result.ExitCode);
        Assert.HasCount(3, channel.Sent);
        CollectionAssert.AreEqual(new byte[] { 0, 5, 0, 0 }, channel.Sent[2].Datagram);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorAfterUploadBlockOne_SendsErrorWithBlockOneToTheTransferEndPoint()
    {
        var channel = Channel([0, 4, 0, 0], ServerError);

        var result = await Run(channel, new MemoryStream(new byte[600]));

        Assert.AreEqual(CurlExitCode.TftpNotFound, result.ExitCode);
        Assert.HasCount(3, channel.Sent);
        CollectionAssert.AreEqual(new byte[] { 0, 5, 0, 1 }, channel.Sent[2].Datagram);
        Assert.AreEqual(TransferEndPoint, channel.Sent[2].Destination);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorAsFirstReplyToADownload_SendsNothing()
    {
        var channel = Channel(ServerError);

        var result = await Run(channel, upload: null);

        Assert.AreEqual(CurlExitCode.TftpNotFound, result.ExitCode);
        Assert.HasCount(1, channel.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ErrorAsFirstReplyToAnUpload_SendsNothing()
    {
        var channel = Channel(ServerError);

        var result = await Run(channel, new MemoryStream(new byte[600]));

        Assert.AreEqual(CurlExitCode.TftpNotFound, result.ExitCode);
        Assert.HasCount(1, channel.Sent);
    }

    private static ScriptedDatagramChannel Channel(params byte[][] datagrams) =>
        new(ServerEndPoint, [.. datagrams.Select(datagram => (datagram, (EndPoint)TransferEndPoint))]);

    private static async Task<TransferResult> Run(ScriptedDatagramChannel channel, Stream? upload)
    {
        var handler = new TftpProtocolHandler(new RecordingDatagramConnector(DatagramOpenResult.Opened(channel)));

        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("tftp://h/dest.txt"),
            Output = new MemoryStream(),
            Upload = upload,
            TimeProvider = new ManualTimeProvider(),
        });
    }
}
