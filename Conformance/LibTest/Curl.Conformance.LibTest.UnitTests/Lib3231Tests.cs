using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.Info;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib3231Tests
{
    /// <summary>An engine whose handles report <see cref="Socket"/> as the active socket, and whose multi handle answers a pending count of <see cref="Pending"/> and a done message for each transfer added.</summary>
    private sealed class Scenario
    {
        public long Socket { get; set; } = 5;

        public long Pending { get; set; } = 1;

        public CurlMultiCode PendingCode { get; set; } = CurlMultiCode.Ok;

        public FakeCurlEngine Engine { get; }

        public Scenario()
        {
            Engine = new FakeCurlEngine { Informing = () => new TransferInfo { ActiveSocket = Socket } };
            Engine.Multi.EachAddedDoneResult = CurlCode.Ok;
            Engine.Multi.GettingInfo = _ => (PendingCode, Pending);
        }
    }

    private static async Task<(LibTestResult Result, PortRun Run)> RunAsync(FakeCurlEngine engine, int testNumber = 3231)
    {
        var run = new PortRun(engine, testNumber, "http://x/3231");
        return (await new Lib3231(TimeProvider.System).RunAsync(run.Context, CancellationToken.None), run);
    }

    [TestMethod]
    public void Constructor_WithoutATimeProvider_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib3231(null!));
        Assert.AreEqual("lib3231", new Lib3231(TimeProvider.System).ProgramName);
    }

    [TestMethod]
    public async Task Arguments_WhenNull_Throw()
    {
        await using CurlLibrary library = CurlGlobal.Init(new FakeCurlEngine());
        var run = new PortRun(new FakeCurlEngine(), 3231, "http://x/");
        var clock = new LibTestClock(TimeProvider.System);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Lib3231(TimeProvider.System).RunAsync(null!, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib3231.TestAsync(null!, run.Steps, library, clock, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib3231.TestAsync(run.Context, null!, library, clock, CancellationToken.None).AsTask());
    }

    [TestMethod]
    [DataRow(3231)]
    [DataRow(3232)]
    public async Task Run_TheHttpTransferWaitsThenGoesOn_LimitsTheRightCountAndEndsOk(int testNumber)
    {
        var scenario = new Scenario();

        var (result, run) = await RunAsync(scenario.Engine, testNumber);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        MultiOptions options = scenario.Engine.Multi.Options;
        Assert.AreEqual(testNumber == 3232 ? 0 : 1, options.MaxHostConnections);
        Assert.AreEqual(testNumber == 3232 ? 1 : 0, options.MaxTotalConnections);
        Assert.AreEqual(2, scenario.Engine.CreatedEasies.Count);
        Assert.AreEqual(2, scenario.Engine.DisposedEasyCount);
        Assert.AreEqual(1, scenario.Engine.Multi.Disposals);
    }

    [TestMethod]
    public async Task Run_OnACleanedUpLibrary_StopsAtTheMultiInit()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 3231, "http://x/");

        await Lib3231.TestAsync(run.Context, run.Steps, library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.Multi, run.Steps.Result);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task Run_WhenAnEasyInitFails_StopsThereAndCleansUpWhatItHas(int failingInit)
    {
        var holder = new PortRun.LibraryHolder();
        FakeCurlEngine engine = failingInit == 1
            ? new FakeCurlEngine { CreatingMulti = () => PortRun.CleanUpWhen(holder, true) }
            : PortRun.CleaningUpOnEasy(holder, 1);
        var run = new PortRun(engine, 3231, "http://x/");
        holder.Library = CurlGlobal.Init(engine);

        await Lib3231.TestAsync(run.Context, run.Steps, holder.Library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
        Assert.AreEqual(failingInit - 1, engine.CreatedEasies.Count);
        Assert.AreEqual(failingInit - 1, engine.DisposedEasyCount);
    }
    [TestMethod]
    public async Task Run_WhenAddingTheConnectOnlyHandleFails_EndsMulti()
    {
        var scenario = new Scenario();
        scenario.Engine.Multi.AddResult = CurlMultiCode.BadHandle;

        var (result, _) = await RunAsync(scenario.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
    }

    [TestMethod]
    public async Task Run_WhenTheConnectOnlyTransferNeedsAPoll_PollsThenCompletes()
    {
        var scenario = new Scenario();
        int polls = 0;
        scenario.Engine.Multi.Polling = () => polls++;
        scenario.Engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));

        var (result, _) = await RunAsync(scenario.Engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(1, polls);
    }

    [TestMethod]
    public async Task Run_WhenAPerformFails_EndsMultiAndWhenAPollFails_EndsMulti()
    {
        var performFails = new Scenario();
        performFails.Engine.Multi.PerformResults.Enqueue((CurlMultiCode.BadHandle, 0));
        var pollFails = new Scenario();
        pollFails.Engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));
        pollFails.Engine.Multi.PollResult = (CurlMultiCode.BadHandle, 0);

        var (performResult, _) = await RunAsync(performFails.Engine);
        var (pollResult, _) = await RunAsync(pollFails.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, performResult.ExitCode);
        Assert.AreEqual((int)LibTestErrorCodes.Multi, pollResult.ExitCode);
    }

    [TestMethod]
    public async Task Run_WhenTheCompletionMessageIsMissing_SaysSoAndEndsFailure()
    {
        var scenario = new Scenario();
        scenario.Engine.Multi.EachAddedDoneResult = null;

        var (result, run) = await RunAsync(scenario.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("Unexpected transfer completion\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_WhenTheConnectOnlyHandleRetainsNoSocket_SaysSoAndEndsFailure()
    {
        var scenario = new Scenario { Socket = -1 };

        var (result, run) = await RunAsync(scenario.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("CONNECT_ONLY did not retain its socket\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_WhenAddingTheHttpHandleFails_EndsMulti()
    {
        var scenario = new Scenario();
        scenario.Engine.Multi.AddResults.Enqueue(CurlMultiCode.Ok);
        scenario.Engine.Multi.AddResults.Enqueue(CurlMultiCode.BadHandle);

        var (result, _) = await RunAsync(scenario.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
    }

    [TestMethod]
    public async Task Run_WhenThePerformAfterTheHttpAddFails_EndsMulti()
    {
        var scenario = new Scenario();
        scenario.Engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 0));
        scenario.Engine.Multi.PerformResults.Enqueue((CurlMultiCode.BadHandle, 0));

        var (result, _) = await RunAsync(scenario.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
    }

    [TestMethod]
    public async Task Run_WhenTheConnectionLimitEvictsTheSocket_SaysSoAndEndsFailure()
    {
        var scenario = new Scenario();
        int performs = 0;
        scenario.Engine.Multi.Performing = () =>
        {
            if (++performs == 2)
            {
                scenario.Socket = -1;
            }
        };

        var (result, run) = await RunAsync(scenario.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("Connection limit evicted the CONNECT_ONLY socket\n", run.Error.ToString());
    }

    [TestMethod]
    [DataRow(CurlMultiCode.Ok, 0L)]
    [DataRow(CurlMultiCode.Ok, 2L)]
    [DataRow(CurlMultiCode.BadHandle, 1L)]
    public async Task Run_WhenTheHttpTransferDidNotWaitForASlot_SaysSoAndEndsFailure(CurlMultiCode code, long pending)
    {
        var scenario = new Scenario { PendingCode = code, Pending = pending };

        var (result, run) = await RunAsync(scenario.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("HTTP transfer did not wait for a connection slot\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_WhenRemovingTheConnectOnlyHandleFails_EndsMulti()
    {
        var scenario = new Scenario();
        scenario.Engine.Multi.RemoveResult = CurlMultiCode.BadHandle;

        var (result, _) = await RunAsync(scenario.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
    }

    [TestMethod]
    public async Task Run_WhenTheHttpTransferNeverCompletes_EndsFailure()
    {
        var scenario = new Scenario();
        int performs = 0;
        scenario.Engine.Multi.Performing = () =>
        {
            if (++performs == 3)
            {
                scenario.Engine.Multi.EachAddedDoneResult = null;
            }
        };

        var (result, run) = await RunAsync(scenario.Engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("Unexpected transfer completion\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_WhenAnExceptionEndsTheTransfers_StillCleansBothHandlesUp()
    {
        var scenario = new Scenario();
        scenario.Engine.Multi.Performing = () => throw new InvalidOperationException("stop");

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => RunAsync(scenario.Engine));

        Assert.AreEqual(2, scenario.Engine.DisposedEasyCount);
    }
}
