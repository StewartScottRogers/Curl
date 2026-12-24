using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Extended.Protocol.Smb.Fakes;

namespace Curl.Extended.Protocol.Smb;

/// <summary>A file that shrinks during the transfer, on either side, fails it (BL-7201).</summary>
public sealed partial class SmbFileTransferTests
{
    [TestMethod]
    public async Task TransferAsync_RefusalCarryingControlCharacters_KeepsThemOutOfTheMessage()
    {
        byte[] refused = [.. SmbRecordedExchange.TreeConnectAccepted, 0x1b, 0x0a];
        refused[3] += 2;
        refused[9] = 1;
        var connection = new ScriptedConnection(refused);

        TransferResult result = await RunAsync(Transfer(connection), connection, SmbRecordedExchange.Host, DownloadPath());

        Assert.AreEqual(CurlExitCode.RemoteFileNotFound, result.ExitCode);
        Assert.AreEqual("Remote file not found", result.ErrorMessage);
    }

    [TestMethod]
    public async Task TransferAsync_DownloadEndingBeforeTheOpenedSize_Exits18AfterClosing()
    {
        var connection = new ScriptedConnection(Replies(ReadResponse(Encoding.ASCII.GetBytes("hello"))));

        TransferResult result = await RunAsync(Transfer(connection), connection, SmbRecordedExchange.Host, DownloadPath());

        int missing = SmbRecordedExchange.FileContent.Length - 5;
        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual($"transfer closed with {missing} bytes remaining to read", result.ErrorMessage);
        Assert.AreEqual(5L, result.BytesTransferred);
        Assert.IsTrue(connection.Sent.AsSpan().EndsWith(
            [.. SmbRecordedExchange.CloseRequest, .. SmbRecordedExchange.TreeDisconnectRequest]));
    }

    [TestMethod]
    public async Task TransferAsync_UploadSourceEndingBeforeItsLength_Exits26WithoutDeclaringBytesItLacks()
    {
        byte[] content = Encoding.ASCII.GetBytes(SmbRecordedExchange.FileContent);
        var connection = new ScriptedConnection(UploadReplies(SmbRecordedExchange.WriteAccepted(content.Length)));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(SmbRecordedExchange.UploadUrl),
            Output = new MemoryStream(),
            Upload = new ShrunkStream(content, 100),
        };

        TransferResult result = await RunAsync(
            new SmbFileTransfer(connection, new SmbMessageReader(connection), UserId, context), connection, SmbRecordedExchange.Host, DownloadPath());

        Assert.AreEqual(CurlExitCode.ReadError, result.ExitCode);
        Assert.AreEqual($"client read function EOF fail, only {content.Length}/100 of needed bytes read", result.ErrorMessage);
        Assert.AreEqual(content.Length, result.Report!.UploadSize);
        Assert.IsTrue(connection.Sent.AsSpan().EndsWith(
            [.. SmbRecordedExchange.WriteRequest, .. SmbRecordedExchange.CloseRequest, .. SmbRecordedExchange.TreeDisconnectRequest]));
    }

    // A file that had more bytes when its length was taken than it has when read.
    private sealed class ShrunkStream(byte[] content, long formerLength) : MemoryStream(content)
    {
        public override long Length => formerLength;
    }
}
