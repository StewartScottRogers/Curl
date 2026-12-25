using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// STD-414: a TCP reset on the POP3 control connection, before a reply is complete, ends with exit 56 and
/// <c>Recv failure: Connection was reset</c> (<c>Connection reset by peer</c> off Windows), where a clean close still prints
/// <c>response reading failed (errno: N)</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd414Tests
{
    private const string Url = "pop3://127.0.0.1:18414/1";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private static ScriptedConnection Reset(string replies, IOException? failure = null) => new(replies.Length == 0 ? [] : [Encoding.Latin1.GetBytes(replies)])
    {
        FailReadsWhenExhausted = true,
        ReadFailure = failure ?? new IOException("reset", new SocketException((int)SocketError.ConnectionReset)),
    };

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task ExecuteAsync_ResetOnCapaOnWindows_ExitsRecvErrorWithTheResetText()
    {
        Pop3Run run = await Pop3Run.ExecuteAsync(Diagnostics, Url, Reset("+OK mock\r\n"));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", run.Result.ErrorMessage);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ExecuteAsync_ResetOnCapaOnLinux_ExitsRecvErrorWithTheResetText()
    {
        Pop3Run run = await Pop3Run.ExecuteAsync(Diagnostics, Url, Reset("+OK mock\r\n"));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual("Recv failure: Connection reset by peer", run.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetOnTheGreeting_ExitsRecvErrorWithARecvFailure()
    {
        Pop3Run run = await Pop3Run.ExecuteAsync(Diagnostics, Url, Reset(string.Empty));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        StringAssert.StartsWith(run.Result.ErrorMessage, "Recv failure: ");
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetWithNoSocketError_KeepsTheResponseReadingFailedText()
    {
        Pop3Run run = await Pop3Run.ExecuteAsync(Diagnostics, Url, Reset("+OK mock\r\n", new IOException("broken")));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(Pop3SessionMessages.ResponseReadingFailed, run.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CleanCloseOnCapa_KeepsTheResponseReadingFailedText()
    {
        Pop3Run run = await Pop3Run.ExecuteAsync(Diagnostics, Url, new ScriptedConnection(Encoding.Latin1.GetBytes("+OK mock\r\n")));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(Pop3SessionMessages.ResponseReadingFailed, run.Result.ErrorMessage);
    }
}
