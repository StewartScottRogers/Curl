using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-513: an FTP control connection the server closes or resets while a reply is read. curl 8.24.0 writes the
/// failure's text and then <c>closing connection #0</c> before the connect phase is over and <c>shutting down
/// connection #0</c> after it, a reused connection included (measured with <c>curlimages/curl:8.24.0</c> and
/// <c>i81b4u/byo-curl:8.24.0-2026121601</c> against a PowerShell mock that closes at <c>PWD</c>, and one that closes
/// 0.2 s after the first <c>226</c>; curl 8.22.0 on Windows against the second says <c>Recv failure: Connection was
/// reset</c>). A closed connection says <c>response reading failed (errno: N)</c>, N being 11 on Linux.
/// </summary>
[TestClass]
public sealed class FitnessStd513ControlReadFailureTests
{
    private const string Greeting = "220 ready\r\n331 Password required\r\n230 Logged in\r\n";

    private const string LoggedIn = Greeting + "257 \"/\" is current directory\r\n";

    private const string Transferred = "229 Entering Extended Passive Mode (|||61744|)\r\n200 Type set\r\n213 5\r\n150 Opening\r\n226 Transfer complete\r\n";

    private static IOException Reset() => new("reset", new SocketException((int)SocketError.ConnectionReset));

    [TestMethod]
    public void RecvFailureConnectionReset_OnWindows_SaysConnectionWasReset() =>
        Assert.AreEqual("Recv failure: Connection was reset", FtpTransferMessages.RecvFailureConnectionReset(true));

    [TestMethod]
    public void RecvFailureConnectionReset_OffWindows_SaysConnectionResetByPeer() =>
        Assert.AreEqual("Recv failure: Connection reset by peer", FtpTransferMessages.RecvFailureConnectionReset(false));

    [TestMethod]
    public void RecvFailure_OnThisPlatform_IsThatPlatformsWords() =>
        Assert.AreEqual(FtpTransferMessages.RecvFailureConnectionReset(OperatingSystem.IsWindows()), FtpTransferMessages.RecvFailure);

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesInsteadOfAnsweringPwd_EchoesTheTextThenClosingConnection()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/f.txt",
            Greeting,
            adjust: context => new TransferContext { Url = context.Url, Output = context.Output, Events = events });

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(FtpTransferMessages.ResponseReadingFailed, run.Result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { FtpTransferMessages.ResponseReadingFailed, "closing connection #0" }, events.Info.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerResetsInsteadOfAnsweringPwd_SaysRecvFailureThenClosingConnection()
    {
        var events = new RecordingTransferEvents();
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting)) { FailReadsWhenExhausted = true, ReadFailure = Reset() };

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/f.txt",
            control,
            new ScriptedConnection(),
            context => new TransferContext { Url = context.Url, Output = context.Output, Events = events });

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(FtpTransferMessages.RecvFailure, run.Result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { FtpTransferMessages.RecvFailure, "closing connection #0" }, events.Info.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ReadFailsWithAnotherIoError_SaysResponseReadingFailed()
    {
        var events = new RecordingTransferEvents();
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting)) { FailReadsWhenExhausted = true, ReadFailure = new IOException("broken pipe") };

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/f.txt",
            control,
            new ScriptedConnection(),
            context => new TransferContext { Url = context.Url, Output = context.Output, Events = events });

        Assert.AreEqual(FtpTransferMessages.ResponseReadingFailed, run.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesAfterTheConnectPhase_EchoesTheTextThenShuttingDownConnection()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/f.txt",
            LoggedIn,
            adjust: context => new TransferContext { Url = context.Url, Output = context.Output, Events = events });

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        CollectionAssert.AreEqual(
            new[] { FtpTransferMessages.ResponseReadingFailed, "shutting down connection #0" },
            events.Info.TakeLast(2).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerResetsAReusedControlConnection_SaysRecvFailureThenShuttingDownConnection()
    {
        var control = new KeepingConnection(new ScriptedConnection(Encoding.Latin1.GetBytes(LoggedIn + Transferred)) { FailReadsWhenExhausted = true, ReadFailure = Reset() });

        TransferResult first = await RunAsync(control, "ftp://127.0.0.1:2121/f.txt", reused: false, new RecordingTransferEvents());
        var events = new RecordingTransferEvents();
        TransferResult second = await RunAsync(control, "ftp://127.0.0.1:2121/g.txt", reused: true, events);

        Assert.IsTrue(first.IsSuccess);
        Assert.AreEqual(CurlExitCode.RecvError, second.ExitCode);
        Assert.AreEqual(FtpTransferMessages.RecvFailure, second.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "Connect data stream passively", FtpTransferMessages.RecvFailure, "shutting down connection #0" },
            events.Info.TakeLast(3).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosedAReusedControlConnection_SaysResponseReadingFailedThenShuttingDownConnection()
    {
        var control = new KeepingConnection(new ScriptedConnection(Encoding.Latin1.GetBytes(LoggedIn + Transferred)));

        await RunAsync(control, "ftp://127.0.0.1:2121/f.txt", reused: false, new RecordingTransferEvents());
        var events = new RecordingTransferEvents();
        TransferResult second = await RunAsync(control, "ftp://127.0.0.1:2121/g.txt", reused: true, events);

        Assert.AreEqual(FtpTransferMessages.ResponseReadingFailed, second.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { FtpTransferMessages.ResponseReadingFailed, "shutting down connection #0" },
            events.Info.TakeLast(2).ToArray());
    }

    private static async Task<TransferResult> RunAsync(KeepingConnection control, string url, bool reused, RecordingTransferEvents events)
    {
        var connector = new QueuedConnector(
            ConnectResult.Connected(control, null, isReused: reused),
            ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes("hello"))));
        var context = new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Events = events };
        return await new FtpProtocolHandler(connector).ExecuteAsync(context);
    }
}
