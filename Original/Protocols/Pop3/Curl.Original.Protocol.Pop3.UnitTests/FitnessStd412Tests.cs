using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// STD-412: a <c>RETR</c> body cut by a TCP reset ends with exit 56 and <c>Recv failure: Connection was reset</c>
/// (<c>Connection reset by peer</c> off Windows) after the bytes already received are written, where a clean close
/// from the server still ends the body with exit 0.
/// </summary>
[TestClass]
public sealed class FitnessStd412Tests
{
    private const string Opening = "+OK mock\r\n+OK\r\nUSER\r\nSASL PLAIN LOGIN\r\n.\r\n";

    private const string PartialBody = "+OK\r\npartial body\r\n";

    private const string Url = "pop3://127.0.0.1:18412/1";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private static ScriptedConnection ResetAfterPartialBody() => new(Encoding.Latin1.GetBytes(Opening + PartialBody))
    {
        FailReadsWhenExhausted = true,
        ReadFailure = new IOException("reset", new SocketException((int)SocketError.ConnectionReset)),
    };

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task ExecuteAsync_BodyCutByResetOnWindows_ExitsRecvErrorWithTheResetText()
    {
        Pop3Run run = await Pop3Run.ExecuteAsync(Diagnostics, Url, ResetAfterPartialBody());

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", run.Result.ErrorMessage);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ExecuteAsync_BodyCutByResetOnLinux_ExitsRecvErrorWithTheResetText()
    {
        Pop3Run run = await Pop3Run.ExecuteAsync(Diagnostics, Url, ResetAfterPartialBody());

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual("Recv failure: Connection reset by peer", run.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyCutByReset_WritesWhatArrivedAndSendsNoQuit()
    {
        ScriptedConnection connection = ResetAfterPartialBody();

        Pop3Run run = await Pop3Run.ExecuteAsync(Diagnostics, Url, connection);

        Assert.AreEqual("partial body", Encoding.Latin1.GetString(run.Output));
        Assert.AreEqual("CAPA\r\nRETR 1\r\n", run.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyCutByCleanClose_ExitsPartialFile()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(Opening + PartialBody));

        Pop3Run run = await Pop3Run.ExecuteAsync(Diagnostics, Url, connection);

        Assert.AreEqual(CurlExitCode.PartialFile, run.Result.ExitCode);
        Assert.AreEqual("partial body", Encoding.Latin1.GetString(run.Output));
    }
}
