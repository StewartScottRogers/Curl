using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib1924Tests
{
    private static async Task<(LibTestResult Result, PortRun Run)> RunAsync(FakeCurlEngine engine, TimeProvider? time = null)
    {
        var run = new PortRun(engine, 1924, "http://x/1924");
        return (await new Lib1924(time ?? TimeProvider.System).RunAsync(run.Context, CancellationToken.None), run);
    }

    private static FakeCurlEngine EngineDoneWith(CurlCode queuedResult)
    {
        var engine = new FakeCurlEngine();
        engine.Multi.EachAddedDoneResult = queuedResult;
        return engine;
    }

    [TestMethod]
    public void Constructor_WithoutATimeProvider_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib1924(null!));
        Assert.AreEqual("lib1924", new Lib1924(TimeProvider.System).ProgramName);
    }

    [TestMethod]
    public async Task Arguments_WhenNull_Throw()
    {
        await using CurlLibrary library = CurlGlobal.Init(new FakeCurlEngine());
        var run = new PortRun(new FakeCurlEngine(), 1924, "http://x/");
        var clock = new LibTestClock(TimeProvider.System);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Lib1924(TimeProvider.System).RunAsync(null!, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib1924.TestAsync(null!, run.Steps, library, clock, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib1924.TestAsync(run.Context, null!, library, clock, CancellationToken.None).AsTask());
    }

    [TestMethod]
    public async Task Run_TheQueuedTransferTimesOut_PrintsItsCodeLimitsConnectionsAndEndsOk()
    {
        FakeCurlEngine engine = EngineDoneWith(CurlCode.OperationTimedOut);

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("queued transfer done: 28\n", run.OutputText);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual(1, engine.Multi.Options.MaxTotalConnections);
        Assert.AreEqual(2, engine.CreatedEasies.Count);
        Assert.AreEqual(2, engine.DisposedEasyCount);
        Assert.AreEqual(2, engine.Multi.Removals);
        Assert.AreEqual(1, engine.Multi.Disposals);
        Assert.AreEqual(TimeSpan.FromMilliseconds(200), engine.CreatedEasies[1].Options.Network.ConnectTimeout);
        Assert.AreEqual(TimeSpan.Zero, engine.CreatedEasies[1].Options.Transfer.Timeout);
    }

    [TestMethod]
    public async Task Run_TheBusyTransferWriteCallback_PausesTheTransfer()
    {
        FakeCurlEngine engine = EngineDoneWith(CurlCode.OperationTimedOut);

        await RunAsync(engine);

        Assert.AreEqual(WriteCallbackResult.Pause, engine.CreatedEasies[0].Options.Callbacks.Write!(new byte[1]));
    }

    [TestMethod]
    public async Task Run_TheQueuedTransferEndsWithAnotherCode_PrintsItAndEndsFailure()
    {
        var (result, run) = await RunAsync(EngineDoneWith(CurlCode.Ok));

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("queued transfer done: 0\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_NoDoneMessageComesInFiftyLoops_SaysTheTransferDidNotTimeOutAndEndsOk()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 2);
        int polls = 0;
        engine.Multi.Polling = () => polls++;

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("queued transfer did not time out\n", run.OutputText);
        Assert.AreEqual(50, polls);
    }

    [TestMethod]
    public async Task Run_AMessageForAnotherTransferOrOfAnotherType_IsSkipped()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 2);
        engine.Multi.DoneResult = CurlCode.Ok;
        engine.Multi.DoneMessageType = CurlMultiMessageType.None;
        engine.Multi.Adding = () => engine.Multi.DoneResult = CurlCode.Ok;

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("queued transfer did not time out\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_AMessageForTheBusyTransfer_IsSkippedUntilTheQueuedOneComes()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.EachAddedDoneResult = CurlCode.OperationTimedOut;

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("queued transfer done: 28\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_OnACleanedUpLibrary_StopsAtTheFirstEasyInit()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 1924, "http://x/");

        await Lib1924.TestAsync(run.Context, run.Steps, library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
    }

    [TestMethod]
    public async Task Run_WhenTheSecondEasyInitFails_StopsThereAndCleansUpTheFirst()
    {
        var holder = new PortRun.LibraryHolder();
        FakeCurlEngine engine = PortRun.CleaningUpOnEasy(holder, 1);
        var run = new PortRun(engine, 1924, "http://x/");
        holder.Library = CurlGlobal.Init(engine);

        await Lib1924.TestAsync(run.Context, run.Steps, holder.Library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
        Assert.AreEqual(1, engine.CreatedEasies.Count);
        Assert.AreEqual(1, engine.DisposedEasyCount);
    }

    [TestMethod]
    public async Task Run_WhenTheMultiInitFails_StopsAndCleansUpBothEasyHandles()
    {
        var holder = new PortRun.LibraryHolder();
        FakeCurlEngine engine = PortRun.CleaningUpOnEasy(holder, 2);
        var run = new PortRun(engine, 1924, "http://x/");
        holder.Library = CurlGlobal.Init(engine);

        await Lib1924.TestAsync(run.Context, run.Steps, holder.Library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.Multi, run.Steps.Result);
        Assert.AreEqual(2, engine.DisposedEasyCount);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task Run_WhenAnAddFails_EndsMultiWithoutLooping(int failingAdd)
    {
        var engine = new FakeCurlEngine();
        engine.Multi.AddResults.Enqueue(failingAdd == 1 ? CurlMultiCode.BadHandle : CurlMultiCode.Ok);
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
}
