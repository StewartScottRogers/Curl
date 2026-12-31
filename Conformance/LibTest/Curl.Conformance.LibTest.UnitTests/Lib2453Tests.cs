using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib2453Tests
{
    private static FakeCurlEngine EngineCounting(params long[] unreadMessages)
    {
        var engine = new FakeCurlEngine();
        var counts = new Queue<long>(unreadMessages);
        engine.Multi.GettingInfo = _ => (CurlMultiCode.Ok, counts.Dequeue());
        engine.Multi.DoneResult = CurlCode.Ok;
        return engine;
    }

    private static async Task<(LibTestResult Result, PortRun Run)> RunAsync(FakeCurlEngine engine)
    {
        var run = new PortRun(engine, 2453, "http://x/2453");
        return (await new Lib2453(TimeProvider.System).RunAsync(run.Context, CancellationToken.None), run);
    }

    [TestMethod]
    public void Constructor_WithoutATimeProvider_Throws()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib2453(null!));
        Assert.AreEqual("lib2453", new Lib2453(TimeProvider.System).ProgramName);
    }

    [TestMethod]
    public async Task Arguments_WhenNull_Throw()
    {
        await using CurlLibrary library = CurlGlobal.Init(new FakeCurlEngine());
        var run = new PortRun(new FakeCurlEngine(), 2453, "http://x/");
        var clock = new LibTestClock(TimeProvider.System);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Lib2453(TimeProvider.System).RunAsync(null!, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib2453.TestAsync(null!, run.Steps, library, clock, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib2453.TestAsync(run.Context, null!, library, clock, CancellationToken.None).AsTask());
    }

    [TestMethod]
    public async Task Run_TheTransferEndsAtOnce_ChecksTheUnreadCountsAndEndsOk()
    {
        var (result, run) = await RunAsync(EngineCounting(0, 1, 0));

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_TheTransferNeedsAPoll_PollsOnceThenChecksTheCounts()
    {
        var engine = EngineCounting(0, 1, 0);
        int polls = 0;
        engine.Multi.Polling = () => polls++;
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 0));

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(1, polls);
    }

    [TestMethod]
    public async Task Run_WhenTheCountCannotBeRead_SaysSoAndEndsMulti()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.GettingInfo = _ => (CurlMultiCode.BadHandle, 0);

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        Assert.AreEqual($"curl_multi_get_offt() failed with code {(int)CurlMultiCode.BadHandle}\n", run.Error.ToString());
    }

    [TestMethod]
    [DataRow(5L, 1L, 0L, 0, "Expected 0 unread completion messages, got 5\n")]
    [DataRow(0L, 0L, 0L, 1, "Expected 1 unread completion messages, got 0\n")]
    [DataRow(0L, 1L, 1L, 1, "Expected 0 unread completion messages, got 1\n")]
    public async Task Run_WhenACountIsWrong_SaysSoAndStopsAsAFailure(long first, long second, long third, int expectedAdds, string line)
    {
        var engine = EngineCounting(first, second, third);
        int adds = 0;
        engine.Multi.Adding = () => adds++;

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual(line, run.Error.ToString());
        Assert.AreEqual(expectedAdds, adds);
    }

    [TestMethod]
    public async Task Run_WhenTheAddFails_EndsMulti()
    {
        var engine = EngineCounting(0);
        engine.Multi.AddResult = CurlMultiCode.BadHandle;

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
    }

    [TestMethod]
    public async Task Run_WhenAPerformInTheLoopFails_EndsMultiWithoutPolling()
    {
        var engine = EngineCounting(0);
        int polls = 0;
        engine.Multi.Polling = () => polls++;
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.BadHandle, 0));

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        Assert.AreEqual(0, polls);
    }

    [TestMethod]
    public async Task Run_WhenThePollFails_SaysSoAndEndsMulti()
    {
        var engine = EngineCounting(0);
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));
        engine.Multi.PollResult = (CurlMultiCode.BadHandle, 0);

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        Assert.AreEqual($"curl_multi_poll() failed with code {(int)CurlMultiCode.BadHandle}\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_WhenTheTransferRunsForever_AbortsTheTest()
    {
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var engine = EngineCounting(0);
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 1);
        engine.Multi.Polling = () => time.Advance(TimeSpan.FromSeconds(61));
        var run = new PortRun(engine, 2453, "http://x/2453");

        LibTestResult result = await new Lib2453(time).RunAsync(run.Context, CancellationToken.None);

        Assert.AreEqual((int)LibTestErrorCodes.RunsForever, result.ExitCode);
        StringAssert.Contains(run.Error.ToString(), "ABORTING TEST, since it seems that it would have run forever");
    }

    [TestMethod]
    [DataRow(false, CurlMultiMessageType.Done, CurlCode.Ok, 0)]
    [DataRow(true, CurlMultiMessageType.None, CurlCode.Ok, 0)]
    [DataRow(true, CurlMultiMessageType.Done, CurlCode.CouldntConnect, 0)]
    [DataRow(true, CurlMultiMessageType.Done, CurlCode.Ok, 1)]
    public async Task Run_WhenTheCompletionMessageIsNotTheOne_SaysSoAndEndsFailure(bool hasMessage, CurlMultiMessageType type, CurlCode code, int messagesLeft)
    {
        var engine = EngineCounting(0, 1);
        engine.Multi.DoneResult = hasMessage ? code : null;
        engine.Multi.DoneMessageType = type;
        engine.Multi.MessagesLeftAfterRead = messagesLeft;

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("Unexpected completion message\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_WhenTheRemovalFails_EndsMulti()
    {
        var engine = EngineCounting(0, 1, 0);
        engine.Multi.RemoveResult = CurlMultiCode.BadHandle;

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
    }

    [TestMethod]
    public async Task Run_WhenTheTransferStillCountsAsRunningAfterTheRemoval_SaysSoAndEndsFailure()
    {
        var engine = EngineCounting(0, 1, 0);
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 0));
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Failure, result.ExitCode);
        Assert.AreEqual("Completed transfer still counted as running\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_WhenThePerformAfterTheRemovalFails_EndsMultiWithoutSayingItStillRuns()
    {
        var engine = EngineCounting(0, 1, 0);
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 0));
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.BadHandle, 1));

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        StringAssert.DoesNotMatch(run.Error.ToString(), new System.Text.RegularExpressions.Regex("still counted"));
    }

    [TestMethod]
    public async Task TestAsync_OnACleanedUpLibrary_StopsAtTheMultiInit()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 2453, "http://x/");

        await Lib2453.TestAsync(run.Context, run.Steps, library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.Multi, run.Steps.Result);
    }

    [TestMethod]
    public async Task TestAsync_WhenTheLibraryGoesAtTheMultiHandle_StopsAtTheEasyInit()
    {
        var holder = new PortRun.LibraryHolder();
        var engine = new FakeCurlEngine { CreatingMulti = () => PortRun.CleanUpWhen(holder, true) };
        var run = new PortRun(engine, 2453, "http://x/");
        holder.Library = CurlGlobal.Init(engine);

        await Lib2453.TestAsync(run.Context, run.Steps, holder.Library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
    }

    [TestMethod]
    public async Task IsTheOneCompletionOf_AMessageForAnotherEasyHandle_IsNotIt()
    {
        await using CurlLibrary library = CurlGlobal.Init(new FakeCurlEngine());
        await using var easy = library.EasyInit();
        await using var other = library.EasyInit();

        Assert.IsTrue(Lib2453.IsTheOneCompletionOf(new Libcurl.Multi.CurlMessage(CurlMultiMessageType.Done, easy, CurlCode.Ok), easy, 0));
        Assert.IsFalse(Lib2453.IsTheOneCompletionOf(new Libcurl.Multi.CurlMessage(CurlMultiMessageType.Done, other, CurlCode.Ok), easy, 0));
        Assert.IsFalse(Lib2453.IsTheOneCompletionOf(null, easy, 0));
    }
}
