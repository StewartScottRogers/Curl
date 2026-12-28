using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-414: a TCP reset on the IMAP control connection, before a response is complete, ends with exit 56 and
/// <c>Recv failure: Connection was reset</c> (<c>Connection reset by peer</c> off Windows), where a clean close still prints
/// <c>response reading failed (errno: N)</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd414Tests
{
    private const string Url = "imap://u:p@127.0.0.1:18414/";

    private static ScriptedConnection Reset(string replies, IOException? failure = null) => new(replies.Length == 0 ? [] : [Encoding.Latin1.GetBytes(replies)])
    {
        FailReadsWhenExhausted = true,
        ReadFailure = failure ?? new IOException("reset", new SocketException((int)SocketError.ConnectionReset)),
    };

    private static async Task<TransferResult> RunAsync(ScriptedConnection connection) =>
        (await ImapRun.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = Stream.Null }, connection)).Result;

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task ExecuteAsync_ResetOnTheGreetingOnWindows_ExitsRecvErrorWithTheResetText()
    {
        TransferResult result = await RunAsync(Reset(string.Empty));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", result.ErrorMessage);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ExecuteAsync_ResetOnTheGreetingOnLinux_ExitsRecvErrorWithTheResetText()
    {
        TransferResult result = await RunAsync(Reset(string.Empty));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Recv failure: Connection reset by peer", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetOnLogin_ExitsRecvErrorWithARecvFailure()
    {
        TransferResult result = await RunAsync(Reset("* OK mock\r\n"));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "Recv failure: ");
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetWithNoSocketError_KeepsTheResponseReadingFailedText()
    {
        TransferResult result = await RunAsync(Reset("* OK mock\r\n", new IOException("broken")));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(ImapSessionMessages.ResponseReadingFailed, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CleanCloseOnLogin_KeepsTheResponseReadingFailedText()
    {
        TransferResult result = await RunAsync(new ScriptedConnection(Encoding.Latin1.GetBytes("* OK mock\r\n")));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(ImapSessionMessages.ResponseReadingFailed, result.ErrorMessage);
    }
}
