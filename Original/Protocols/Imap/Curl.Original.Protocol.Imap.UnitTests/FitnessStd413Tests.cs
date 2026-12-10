using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-413: a <c>FETCH</c> literal cut by a TCP reset ends with exit 56 and <c>Recv failure: Connection was reset</c>
/// (<c>Connection reset by peer</c> off Windows) after the bytes already received are written, where a clean close
/// inside the literal still ends with exit 18.
/// </summary>
[TestClass]
public sealed class FitnessStd413Tests
{
    private const string Url = "imap://127.0.0.1:18413/INBOX/;UID=1";

    private const string CutFetch = "* OK mock\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n"
        + "A002 OK SELECT completed\r\n* 1 FETCH (BODY[] {50}\r\nhello";

    private static ScriptedConnection ResetAfterPartialLiteral() => new(Encoding.Latin1.GetBytes(CutFetch))
    {
        FailReadsWhenExhausted = true,
        ReadFailure = new IOException("reset", new SocketException((int)SocketError.ConnectionReset)),
    };

    private static async Task<(ImapRun Run, string Output)> RunAsync(ScriptedConnection connection)
    {
        var output = new MemoryStream();
        ImapRun run = await ImapRun.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = output }, connection);
        return (run, Encoding.Latin1.GetString(output.ToArray()));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task ExecuteAsync_LiteralCutByResetOnWindows_ExitsRecvErrorWithTheResetText()
    {
        (ImapRun run, _) = await RunAsync(ResetAfterPartialLiteral());

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", run.Result.ErrorMessage);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ExecuteAsync_LiteralCutByResetOnLinux_ExitsRecvErrorWithTheResetText()
    {
        (ImapRun run, _) = await RunAsync(ResetAfterPartialLiteral());

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual("Recv failure: Connection reset by peer", run.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_LiteralCutByResetWithNoSocketError_ExitsRecvErrorWithCurlsOwnText()
    {
        ScriptedConnection connection = ResetAfterPartialLiteral();
        connection.ReadFailure = new IOException("broken");

        (ImapRun run, string output) = await RunAsync(connection);

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual("Failure when receiving data from the peer", run.Result.ErrorMessage);
        Assert.AreEqual("hello", output);
    }

    [TestMethod]
    public async Task ExecuteAsync_LiteralCutByCleanClose_StillExitsPartialFile()
    {
        (ImapRun run, string output) = await RunAsync(new ScriptedConnection(Encoding.Latin1.GetBytes(CutFetch)));

        Assert.AreEqual(CurlExitCode.PartialFile, run.Result.ExitCode);
        Assert.AreEqual("end of response with 45 bytes missing", run.Result.ErrorMessage);
        Assert.AreEqual("hello", output);
    }
}
