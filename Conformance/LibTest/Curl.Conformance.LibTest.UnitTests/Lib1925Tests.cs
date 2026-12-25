using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib1925Tests
{
    private static async Task<(LibTestResult Result, PortRun Run)> RunAsync(FakeCurlEngine engine, TimeProvider? time = null)
    {
        var run = new PortRun(engine, 1925, "ws://x/1925");
        return (await new Lib1925(time ?? TimeProvider.System).RunAsync(run.Context, CancellationToken.None), run);
    }

    private static FakeCurlEngine EngineDoneWith(CurlCode result)
    {
        var engine = new FakeCurlEngine();
        engine.Multi.EachAddedDoneResult = result;
        return engine;
    }

    [TestMethod]
    public void Constructor_WithoutATimeProvider_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib1925(null!));
        Assert.AreEqual("lib1925", new Lib1925(TimeProvider.System).ProgramName);
    }

    [TestMethod]
    public async Task Arguments_WhenNull_Throw()
    {
        await using CurlLibrary library = CurlGlobal.Init(new FakeCurlEngine());
        var run = new PortRun(new FakeCurlEngine(), 1925, "ws://x/");
        var clock = new LibTestClock(TimeProvider.System);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Lib1925(TimeProvider.System).RunAsync(null!, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib1925.TestAsync(null!, run.Steps, library, clock, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib1925.TestAsync(run.Context, null!, library, clock, CancellationToken.None).AsTask());
    }

    [TestMethod]
    public async Task Run_TheTransferTimesOut_PrintsItsCodeSetsTheConnectTimeoutAndEndsOk()
    {
        FakeCurlEngine engine = EngineDoneWith(CurlCode.OperationTimedOut);

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("transfer done: 28\n", run.OutputText);
        Assert.AreEqual(1, engine.CreatedEasies.Count);
        Assert.AreEqual(1, engine.DisposedEasyCount);
        Assert.AreEqual(1, engine.Multi.Removals);
        Assert.AreEqual(1, engine.Multi.Disposals);
        Assert.AreEqual("ws://x/1925", engine.CreatedEasies[0].Options.Network.Url);
        Assert.AreEqual(TimeSpan.FromMilliseconds(200), engine.CreatedEasies[0].Options.Network.ConnectTimeout);
        Assert.AreEqual(TimeSpan.Zero, engine.CreatedEasies[0].Options.Transfer.Timeout);
    }

    [TestMethod]
    public async Task Run_TheTransferEndsWithAnotherCode_PrintsItAndEndsFailure()
    {
        var (result, run) = await RunAsync(EngineDoneWith(CurlCode.Ok));

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("transfer done: 0\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_NoDoneMessageComesInFiftyLoops_SaysTheTransferDidNotTimeOut()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 1);
        int polls = 0;
        engine.Multi.Polling = () => polls++;

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("transfer did not time out\n", run.OutputText);
        Assert.AreEqual(50, polls);
    }

    [TestMethod]
    public async Task Run_AMessageOfAnotherType_IsNotTheVerdict()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 1);
        engine.Multi.DoneResult = CurlCode.OperationTimedOut;
        engine.Multi.DoneMessageType = CurlMultiMessageType.None;
        engine.Multi.Adding = () => engine.Multi.DoneResult = CurlCode.OperationTimedOut;

        var (_, run) = await RunAsync(engine);

        Assert.AreEqual("transfer did not time out\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_TheUpgradeRequestGoesOut_PausesReceivingOnceOnly()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 1);
        engine.Multi.Performing = () => engine.CreatedEasies[0].Options.Callbacks.Debug!(CurlInfoType.HeaderOut, default);

        await RunAsync(engine);

        CollectionAssert.AreEqual(new[] { CurlPause.Receive }, engine.Pauses);
    }

    [TestMethod]
    public async Task Run_NoUpgradeRequestGoesOut_NeverPauses()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 1);
        engine.Multi.Performing = () => engine.CreatedEasies[0].Options.Callbacks.Debug!(CurlInfoType.HeaderIn, default);

        await RunAsync(engine);

        Assert.AreEqual(0, engine.Pauses.Count);
    }

    [TestMethod]
    public async Task Run_OnACleanedUpLibrary_StopsAtTheEasyInit()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 1925, "ws://x/");

        await Lib1925.TestAsync(run.Context, run.Steps, library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
    }

    [TestMethod]
    public async Task Run_WhenTheMultiInitFails_StopsAndCleansUpTheEasyHandle()
    {
        var holder = new PortRun.LibraryHolder();
        FakeCurlEngine engine = PortRun.CleaningUpOnEasy(holder, 1);
        var run = new PortRun(engine, 1925, "ws://x/");
        holder.Library = CurlGlobal.Init(engine);

        await Lib1925.TestAsync(run.Context, run.Steps, holder.Library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.Multi, run.Steps.Result);
        Assert.AreEqual(1, engine.DisposedEasyCount);
    }

    [TestMethod]
    public async Task Run_WhenTheAddFails_EndsMultiWithoutLooping()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.AddResults.Enqueue(CurlMultiCode.BadHandle);
        int performs = 0;
        engine.Multi.Performing = () => performs++;

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        Assert.AreEqual(0, performs);
    }

    [TestMethod]
    public async Task Run_WhenAPerformFails_EndsMultiWithoutPolling()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.BadHandle, 0));
        int polls = 0;
        engine.Multi.Polling = () => polls++;

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        Assert.AreEqual(0, polls);
    }

    [TestMethod]
    public async Task Run_WhenAPollFails_EndsMulti()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PollResult = (CurlMultiCode.BadHandle, 0);

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Run_WhenTheProgramRunsForever_AbortsTheTestAfterThePerformOrThePoll(bool slowPerform)
    {
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var engine = new FakeCurlEngine();
        if (slowPerform)
        {
            engine.Multi.Performing = () => time.Advance(TimeSpan.FromSeconds(61));
        }
        else
        {
            engine.Multi.Polling = () => time.Advance(TimeSpan.FromSeconds(61));
        }

        var (result, run) = await RunAsync(engine, time);

        Assert.AreEqual((int)LibTestErrorCodes.RunsForever, result.ExitCode);
        StringAssert.Contains(run.Error.ToString(), "ABORTING TEST, since it seems that it would have run forever");
    }

    [TestMethod]
    public async Task Run_WhenThePollTakesTooLong_AbortsAtOnceWithoutPerformingAgain()
    {
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var engine = new FakeCurlEngine();
        int performs = 0;
        engine.Multi.Performing = () => performs++;
        engine.Multi.Polling = () => time.Advance(TimeSpan.FromSeconds(61));

        var (result, _) = await RunAsync(engine, time);

        Assert.AreEqual((int)LibTestErrorCodes.RunsForever, result.ExitCode);
        Assert.AreEqual(1, performs);
    }
}
