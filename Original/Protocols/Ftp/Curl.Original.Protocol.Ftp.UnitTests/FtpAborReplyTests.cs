using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins what a bounded range (<c>-r 0-4</c>) does when <c>ABOR</c> cannot be sent or its reply cannot
/// be read: the transfer's outcome is already decided, so it still succeeds (BL-6760).
/// </summary>
[TestClass]
public sealed class FtpAborReplyTests
{
    private const string Url = "ftp://127.0.0.1:18321/dir/f.txt";

    private const string Sized =
        "220 Recorder ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n250 OK\r\n" +
        "229 Entering Extended Passive Mode (|||61744|)\r\n200 Type set\r\n213 10\r\n150 Opening BINARY mode data connection\r\n";

    private const string SentBeforeAbor = "USER anonymous\r\nPASS ftp@example.com\r\nPWD\r\nCWD dir\r\nEPSV\r\nTYPE I\r\nSIZE f.txt\r\nRETR f.txt\r\n";

    [TestMethod]
    public async Task ExecuteAsync_AborCannotBeSent_StillSucceeds()
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(Sized)) { WritesBeforeFailure = 8 };

        FtpRun run = await RunAsync(control);

        Assert.AreEqual(SentBeforeAbor, run.Sent);
        Assert.AreEqual(TransferResult.Success(5), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_OversizedReplyToAbor_StillSucceeds()
    {
        FtpRun run = await RunAsync(ScriptedConnection.FromReplies(Sized + "226 " + new string('x', 70000)));

        Assert.AreEqual(SentBeforeAbor + "ABOR\r\n", run.Sent);
        Assert.AreEqual(TransferResult.Success(5), run.Result);
    }

    [TestMethod]
    public async Task ExecuteAsync_NulByteInTheReplyToAbor_StillSucceeds()
    {
        FtpRun run = await RunAsync(ScriptedConnection.FromReplies(Sized + "226 Transfer\0 complete\r\n"));

        Assert.AreEqual(SentBeforeAbor + "ABOR\r\n", run.Sent);
        Assert.AreEqual(TransferResult.Success(5), run.Result);
    }

    private static Task<FtpRun> RunAsync(ScriptedConnection control) =>
        FtpRun.ExecuteAsync(Url, control, new ScriptedConnection("0123456789"u8.ToArray()), c => new TransferContext { Url = c.Url, Output = c.Output, Range = ByteRange.Bounded(0, 4) });
}
