using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-440: an <c>APPEND</c> upload cut by a TCP reset ends with exit 55 and <c>Send failure: Connection was reset</c>
/// (<c>Connection reset by peer</c> off Windows), not exit 56 from the read that follows.
/// </summary>
[TestClass]
public sealed class FitnessStd440Tests
{
    private const string Replies = "* OK [CAPABILITY IMAP4rev1] ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK done\r\n+ go\r\n";

    private static async Task<(TransferResult Result, string Sent)> UploadAsync(IOException failure)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(Replies))
        {
            WritesBeforeFailure = 2,
            WriteFailure = failure,
            FailReadsWhenExhausted = true,
            ReadFailure = new IOException("reset", new SocketException((int)SocketError.ConnectionReset)),
        };
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18440/INBOX"),
            Output = Stream.Null,
            Upload = new MemoryStream(Encoding.Latin1.GetBytes("Subject: hi\r\n\r\nbody\r\n")),
            Progress = new RecordingTransferProgress(),
        };
        ImapRun run = await ImapRun.ExecuteAsync(context, connection);
        return (run.Result, run.Sent);
    }

    private static IOException Reset() => new("reset", new SocketException((int)SocketError.ConnectionReset));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task ExecuteAsync_AppendResetOnWindows_ExitsSendErrorWithTheResetText()
    {
        (TransferResult result, string sent) = await UploadAsync(Reset());

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual("Send failure: Connection was reset", result.ErrorMessage);
        Assert.DoesNotContain("LOGOUT", sent, StringComparison.Ordinal);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ExecuteAsync_AppendResetOnLinux_ExitsSendErrorWithTheResetText()
    {
        (TransferResult result, _) = await UploadAsync(Reset());

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual("Send failure: Connection reset by peer", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_AppendWriteFailsWithNoSocketError_ExitsSendErrorWithTheSendErrorText()
    {
        (TransferResult result, _) = await UploadAsync(new IOException("broken"));

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual(ImapSessionMessages.SendFailed, result.ErrorMessage);
    }

    [TestMethod]
    public async Task SendBytesAsync_WriteFails_ThrowsAndReportsNothing()
    {
        var events = new RecordingTransferEvents();
        var channel = new ImapControlChannel(new ScriptedConnection { WritesBeforeFailure = 0 }, events, CancellationToken.None);

        await Assert.ThrowsExactlyAsync<ImapSendFailedException>(async () => await channel.SendBytesAsync(new byte[] { 1, 2 }));

        Assert.IsEmpty(events.Transcript);
    }
}
