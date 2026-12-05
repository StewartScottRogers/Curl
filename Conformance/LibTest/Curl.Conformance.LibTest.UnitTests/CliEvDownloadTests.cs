using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

/// <summary>Pins <see cref="CliEvDownload"/>, its command line and its socket-action loop against upstream's <c>cli_ev_download.c</c> (curl 8.23.0).</summary>
[TestClass]
public sealed class CliEvDownloadTests
{
    private static readonly CurlSocket First = new(5);
    private static readonly CurlSocket Second = new(6);

    [TestMethod]
    public void ProgramName_IsTheToolNameCase2330Gives()
    {
        Assert.AreEqual("cli_ev_download", new CliEvDownload(TimeProvider.System).ProgramName);
        Assert.ThrowsExactly<ArgumentNullException>(() => new CliEvDownload(null!));
    }

    [TestMethod]
    public async Task RunAsync_NullContext_Throws()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new CliEvDownload(TimeProvider.System).RunAsync(null!, CancellationToken.None));
    }

    [TestMethod]
    public async Task RunAsync_NoEngine_WritesTheInitFailureAndAnswersThree()
    {
        var run = new PortRun(null, 2330, "ftp://x/1");

        LibTestResult result = await new CliEvDownload(TimeProvider.System).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(3, result.ExitCode);
        Assert.AreEqual("curl_global_init() failed\n", run.Error.ToString());
    }

    [TestMethod]
    [DataRow(new[] { "-h" }, 2, "usage: [options] url\n")]
    [DataRow(new[] { "-x", "ftp://x/1" }, 1, "invalid option\nusage: ")]
    [DataRow(new[] { "-n" }, 1, "invalid option\nusage: ")]
    [DataRow(new[] { "-t", "soon", "ftp://x/1" }, 1, "invalid timeout\nusage: ")]
    [DataRow(new[] { "-m", "", "ftp://x/1" }, 1, "invalid timeout\nusage: ")]
    [DataRow(new string[0], 2, "not enough arguments\nusage: ")]
    [DataRow(new[] { "ftp://x/1", "ftp://x/2" }, 2, "not enough arguments\nusage: ")]
    public async Task RunAsync_RefusedCommandLine_WritesTheMessageAndTheUsageAndAnswersItsCode(string[] arguments, int expectedExitCode, string expectedStart)
    {
        var run = new PortRun(new FakeCurlEngine(), 2330, arguments);

        LibTestResult result = await new CliEvDownload(TimeProvider.System).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(expectedExitCode, result.ExitCode);
        StringAssert.StartsWith(run.Error.ToString(), expectedStart);
        Assert.Contains("  -m ms          test time limit per transfer (default: 30000)\n", run.Error.ToString());
        Assert.IsEmpty(((FakeCurlEngine)run.Context.Engine!).CreatedEasies);
    }

    [TestMethod]
    public void Parse_OptionsWithValuesInTheWordOrTheNextOne_ReadsEachAndTheUrl()
    {
        CliEvDownloadArguments? parsed = CliEvDownloadArguments.Parse(["-n", "3", "-C", "ca.pem", "-t100", "-m200x", "-", "--", "ftp://x/1"], new StringWriter(), out int exitCode);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(3, parsed!.TransferCount);
        Assert.AreEqual("ca.pem", parsed.CertificateFile);
        Assert.AreEqual(100, parsed.ResponseTimeoutMilliseconds);
        Assert.AreEqual(200, parsed.TestTimeoutMilliseconds);
        Assert.AreEqual("ftp://x/1", parsed.Url);
    }

    [TestMethod]
    public void Parse_NoOptions_KeepsTheDefaults()
    {
        CliEvDownloadArguments? parsed = CliEvDownloadArguments.Parse(["ftp://x/1"], new StringWriter(), out _);

        Assert.AreEqual(5, parsed!.TransferCount);
        Assert.IsNull(parsed.CertificateFile);
        Assert.AreEqual(0, parsed.ResponseTimeoutMilliseconds);
        Assert.AreEqual(30000, parsed.TestTimeoutMilliseconds);
    }

    [TestMethod]
    [DataRow("x")]
    [DataRow("")]
    [DataRow("99999999999999999999")]
    public void Parse_TransferCountThatIsNoNumber_KeepsTheDefault(string value)
    {
        CliEvDownloadArguments? parsed = CliEvDownloadArguments.Parse(["-n", value, "ftp://x/1"], new StringWriter(), out int exitCode);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(5, parsed!.TransferCount);
    }

    [TestMethod]
    public async Task RunAsync_TwoTransfers_DownloadsThemSeriallyWithTheOptionsAndWritesTheProgressLines()
    {
        var engine = new FakeCurlEngine();
        FakeMultiTransfer multi = engine.Multi;
        multi.EachAddedDoneResult = CurlCode.Ok;
        var actions = new List<string>();
        multi.SocketActing = (socket, events) =>
        {
            actions.Add(socket == CurlMultiSockets.Timeout ? "timeout" : $"{socket.Handle}:{events}");
            return (CurlMultiCode.Ok, socket == CurlMultiSockets.Timeout ? Socket(multi, First, CurlPoll.In) + 1 : Socket(multi, First, CurlPoll.Remove) + 1);
        };
        var run = new PortRun(engine, 2330, "-n", "2", "-t", "1000", "-C", "ca.pem", "ftp://x/1");

        LibTestResult result = await new CliEvDownload(new ManualTimeProvider(DateTimeOffset.UnixEpoch)).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(
            "[t-0] STARTED\n[ev] socket fd=5 what=1, tracking 1\n[ev] socket fd=5 what=4, tracking 0\n[t-0] FINISHED with result 0\n[t-0] sockets tracked after done: 0\n" +
            "[t-1] STARTED\n[ev] socket fd=5 what=1, tracking 1\n[ev] socket fd=5 what=4, tracking 0\n[t-1] FINISHED with result 0\n[t-1] sockets tracked after done: 0\n" +
            "[ev] final: watched=0 socks_left=0\n",
            run.Error.ToString());
        CollectionAssert.AreEqual(new[] { "timeout", "5:In", "timeout", "5:In" }, actions);
        Assert.HasCount(2, engine.CreatedEasies);
        foreach (var easy in engine.CreatedEasies)
        {
            Assert.AreEqual("ftp://x/1", easy.Options.Network.Url);
            Assert.IsTrue(easy.Options.Network.ForbidReuse);
            Assert.IsTrue(easy.Options.Behaviour.Verbose);
            Assert.AreEqual(TimeSpan.FromSeconds(1), easy.Options.Network.ServerResponseTimeout);
            Assert.AreEqual("ca.pem", easy.Options.Tls.Origin.CertificateAuthorityFile);
        }

        Assert.AreEqual(2, multi.Removals);
    }

    [TestMethod]
    public async Task RunAsync_NoResponseTimeoutOrCertificateFile_LeavesThoseOptionsAtLibcurlsDefaults()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.EachAddedDoneResult = CurlCode.Ok;
        engine.Multi.SocketActing = (_, _) => (CurlMultiCode.Ok, 1);
        var run = new PortRun(engine, 2330, "-n", "1", "ftp://x/1");

        await new CliEvDownload(new ManualTimeProvider(DateTimeOffset.UnixEpoch)).RunAsync(run.Context, CancellationToken.None);

        var options = engine.CreatedEasies.Single().Options;
        Assert.AreEqual(TimeSpan.FromSeconds(60), options.Network.ServerResponseTimeout);
        Assert.IsNull(options.Tls.Origin.CertificateAuthorityFile);
    }

    [TestMethod]
    public async Task RunAsync_ATransferThatFails_StopsAfterItAndAnswersItsResult()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.EachAddedDoneResult = CurlCode.OperationTimedOut;
        engine.Multi.SocketActing = (_, _) => (CurlMultiCode.Ok, 1);
        var run = new PortRun(engine, 2330, "-n", "3", "ftp://x/1");

        LibTestResult result = await new CliEvDownload(new ManualTimeProvider(DateTimeOffset.UnixEpoch)).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(28, result.ExitCode);
        Assert.HasCount(1, engine.CreatedEasies);
        Assert.Contains("[t-0] FINISHED with result 28\n", run.Error.ToString());
        Assert.EndsWith("[ev] final: watched=0 socks_left=0\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task RunAsync_SocketsLeftAfterATransfer_CountsThemAsWatchedAndDrainsForFiveSeconds()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var engine = new FakeCurlEngine();
        FakeMultiTransfer multi = engine.Multi;
        multi.EachAddedDoneResult = CurlCode.Ok;
        multi.Waiting = () => clock.Advance(TimeSpan.FromSeconds(1));
        multi.SocketActing = (socket, _) => (CurlMultiCode.Ok, socket == CurlMultiSockets.Timeout ? Socket(multi, First, CurlPoll.In) + 1 : 1);
        var run = new PortRun(engine, 2330, "-n", "1", "ftp://x/1");

        LibTestResult result = await new CliEvDownload(clock).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        Assert.Contains("[t-0] sockets tracked after done: 1\n", run.Error.ToString());
        Assert.EndsWith("[ev] final: watched=1 socks_left=1\n", run.Error.ToString());
        Assert.AreEqual(1 + 5, multi.WaitTimeouts.Count);
    }

    [TestMethod]
    public async Task RunAsync_ASocketActionFailingWhileDraining_EndsTheDrain()
    {
        var engine = new FakeCurlEngine();
        FakeMultiTransfer multi = engine.Multi;
        multi.EachAddedDoneResult = CurlCode.Ok;
        int inActions = 0;
        multi.SocketActing = (socket, _) => socket == CurlMultiSockets.Timeout
            ? (CurlMultiCode.Ok, Socket(multi, First, CurlPoll.In) + 1)
            : (++inActions == 1 ? CurlMultiCode.Ok : CurlMultiCode.BadSocket, 1);
        var run = new PortRun(engine, 2330, "-n", "1", "ftp://x/1");

        await new CliEvDownload(new ManualTimeProvider(DateTimeOffset.UnixEpoch)).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(2, inActions);
        Assert.EndsWith("[ev] final: watched=1 socks_left=1\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task RunAsync_ASocketActionFailingDuringATransfer_WritesMultiFailureAndAnswersOne()
    {
        var engine = new FakeCurlEngine();
        FakeMultiTransfer multi = engine.Multi;
        multi.SocketActing = (socket, _) => socket == CurlMultiSockets.Timeout
            ? (CurlMultiCode.Ok, Socket(multi, First, CurlPoll.In) + 1)
            : (CurlMultiCode.BadSocket, 0);
        var run = new PortRun(engine, 2330, "ftp://x/1");

        LibTestResult result = await new CliEvDownload(new ManualTimeProvider(DateTimeOffset.UnixEpoch)).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(1, result.ExitCode);
        Assert.EndsWith("[t-0] multi failure\n", run.Error.ToString());
        Assert.HasCount(1, engine.CreatedEasies);
    }

    [TestMethod]
    public async Task RunAsync_NoDoneMessageWithinTheTimeLimit_WritesTimedOutAndAnswersOne()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var engine = new FakeCurlEngine();
        FakeMultiTransfer multi = engine.Multi;
        multi.DoneMessageType = (CurlMultiMessageType)7;
        multi.DoneResult = CurlCode.Ok;
        multi.Waiting = () => clock.Advance(TimeSpan.FromSeconds(4));
        multi.SocketActing = (_, _) => (CurlMultiCode.Ok, 1);
        var run = new PortRun(engine, 2330, "-m", "3000", "ftp://x/1");

        LibTestResult result = await new CliEvDownload(clock).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(1, result.ExitCode);
        Assert.EndsWith("[t-0] STARTED\n[t-0] transfer timed out\n", run.Error.ToString());
        Assert.AreEqual(1, multi.Removals);
    }

    [TestMethod]
    public async Task RunAsync_TimerAndSocketCallbacks_DriveTheWaitAndTheSocketActions()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var engine = new FakeCurlEngine();
        FakeMultiTransfer multi = engine.Multi;
        var actions = new List<string>();
        int timeouts = 0;
        multi.SocketActing = (socket, events) =>
        {
            actions.Add(socket == CurlMultiSockets.Timeout ? "timeout" : $"{socket.Handle}:{events}");
            if (socket != CurlMultiSockets.Timeout)
            {
                return (CurlMultiCode.Ok, 1);
            }

            // The first timer action registers sockets and a timer 50 ms away; the second switches the timer off.
            return (CurlMultiCode.Ok, ++timeouts == 1 ? Timer(multi, 50) + Socket(multi, First, CurlPoll.In) + Socket(multi, First, CurlPoll.In | CurlPoll.Out) + Socket(multi, Second, CurlPoll.None) + Socket(multi, Third, CurlPoll.Remove) + 1 : Timer(multi, -1) + 1);
        };
        int waits = 0;
        // The sockets stay tracked, so the drain after the transfer ends only when the clock runs past its five seconds.
        multi.Waiting = () => _ = ++waits == 1 ? Advance(clock, 60) : waits == 2 ? Finish(multi) : Advance(clock, 6000);
        var run = new PortRun(engine, 2330, "-n", "1", "ftp://x/1");

        LibTestResult result = await new CliEvDownload(clock).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(0, result.ExitCode);
        CollectionAssert.AreEqual(new[] { TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(100) }, multi.WaitTimeouts.Take(2).ToArray());
        CollectionAssert.AreEqual(new[] { "timeout", "5:In, Out", "timeout" }, actions.Take(3).ToArray());
        Assert.Contains("[ev] socket fd=5 what=3, tracking 1\n", run.Error.ToString());
        Assert.Contains("[ev] socket fd=6 what=0, tracking 2\n", run.Error.ToString());
        Assert.Contains("[ev] socket fd=7 what=4, tracking 2\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task RunAsync_TimerNotYetElapsed_DoesNotActOnTheTimer()
    {
        var engine = new FakeCurlEngine();
        FakeMultiTransfer multi = engine.Multi;
        multi.EachAddedDoneResult = CurlCode.Ok;
        int timeouts = 0;
        multi.SocketActing = (_, _) => (CurlMultiCode.Ok, ++timeouts == 1 ? Timer(multi, 5000) + 1 : 1);
        var run = new PortRun(engine, 2330, "-n", "1", "ftp://x/1");

        await new CliEvDownload(new ManualTimeProvider(DateTimeOffset.UnixEpoch)).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(1, timeouts);
        Assert.AreEqual(TimeSpan.FromMilliseconds(100), multi.WaitTimeouts[0]);
    }

    [TestMethod]
    public async Task RunAsync_MoreThanEightSockets_RefusesTheNinthWithMinusOne()
    {
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var engine = new FakeCurlEngine();
        FakeMultiTransfer multi = engine.Multi;
        int refused = 0;
        multi.EachAddedDoneResult = CurlCode.Ok;
        multi.Waiting = () => clock.Advance(TimeSpan.FromSeconds(6));
        multi.SocketActing = (_, _) =>
        {
            if (refused > 0)
            {
                return (CurlMultiCode.Ok, 1);
            }

            for (int handle = 1; handle <= 9; handle++)
            {
                refused += Socket(multi, new CurlSocket(handle), CurlPoll.In) == -1 ? 1 : 0;
            }

            return (CurlMultiCode.Ok, 1);
        };
        var run = new PortRun(engine, 2330, "-n", "1", "ftp://x/1");

        await new CliEvDownload(clock).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual(1, refused);
        Assert.Contains("[ev] too many sockets to track\n", run.Error.ToString());
        Assert.Contains("[ev] socket fd=8 what=1, tracking 8\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task RunAsync_NoEasyHandle_WritesFailedSetupAndAnswersOne()
    {
        var holder = new PortRun.LibraryHolder();
        var engine = new FakeCurlEngine { CreatingMulti = () => PortRun.CleanUpWhen(holder, true) };
        var run = new PortRun(engine, 2330, "ftp://x/1");
        holder.Library = CurlGlobal.Init(engine);
        CliEvDownloadArguments arguments = CliEvDownloadArguments.Parse(run.Context.Arguments, TextWriter.Null, out _)!;

        int result = await new CliEvDownloadRun(run.Context, TimeProvider.System, arguments).TestAsync(holder.Library, CancellationToken.None);

        Assert.AreEqual(1, result);
        Assert.AreEqual("[t-0] FAILED setup\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task TestAsync_LibraryAlreadyCleanedUp_WritesTheMultiInitFailureAndAnswersThree()
    {
        var run = new PortRun(new FakeCurlEngine(), 2330, "ftp://x/1");
        CliEvDownloadArguments arguments = CliEvDownloadArguments.Parse(run.Context.Arguments, TextWriter.Null, out _)!;

        int result = await new CliEvDownloadRun(run.Context, TimeProvider.System, arguments).TestAsync(await PortRun.CleanedUpLibraryAsync(), CancellationToken.None);

        Assert.AreEqual(3, result);
        Assert.AreEqual("curl_multi_init() failed\n", run.Error.ToString());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new CliEvDownloadRun(run.Context, TimeProvider.System, arguments).TestAsync(null!, CancellationToken.None));
    }

    [TestMethod]
    public void Ported_HoldsCliEvDownloadByItsToolName()
    {
        Assert.IsNotNull(LibTestPrograms.Ported.Find("cli_ev_download"));
    }

    private static readonly CurlSocket Third = new(7);

    private static int Timer(FakeMultiTransfer multi, long milliseconds) => multi.Options.Timer!(milliseconds);

    private static int Socket(FakeMultiTransfer multi, CurlSocket socket, CurlPoll what) => multi.Options.Socket!(multi.Added!, socket, what, null);

    private static int Advance(ManualTimeProvider clock, int milliseconds)
    {
        clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        return 0;
    }

    private static int Finish(FakeMultiTransfer multi)
    {
        multi.DoneResult = CurlCode.Ok;
        return 0;
    }
}
