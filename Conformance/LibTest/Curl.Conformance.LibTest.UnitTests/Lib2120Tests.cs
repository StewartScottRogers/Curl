using System.Text;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib2120Tests
{
    private static async Task<(LibTestResult Result, PortRun Run)> RunAsync(FakeCurlEngine engine, int testNumber = 2120)
    {
        var run = new PortRun(engine, testNumber, "http://x/2120");
        return (await new Lib2120().RunAsync(run.Context, CancellationToken.None), run);
    }

    /// <summary>Makes each perform of the multi handle give the write callback the chunks of the next group.</summary>
    private static List<long> FeedPerforms(FakeCurlEngine engine, params string[][] chunksPerPerform)
    {
        var answers = new List<long>();
        int performs = 0;
        engine.Multi.Performing = () =>
        {
            foreach (string chunk in chunksPerPerform[performs++])
            {
                answers.Add(engine.CreatedEasies[0].Options.Callbacks.Write!(Encoding.ASCII.GetBytes(chunk)));
            }
        };
        return answers;
    }

    private static FakeCurlEngine EngineWhoseTransferEnds(CurlCode transferResult)
    {
        var engine = new FakeCurlEngine();
        engine.Multi.DoneResult = transferResult;
        return engine;
    }

    [TestMethod]
    public void ProgramName_IsLib2120() => Assert.AreEqual("lib2120", new Lib2120().ProgramName);

    [TestMethod]
    public async Task Arguments_WhenNull_Throw()
    {
        await using CurlLibrary library = CurlGlobal.Init(new FakeCurlEngine());
        var run = new PortRun(new FakeCurlEngine(), 2120, "http://x/");

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => new Lib2120().RunAsync(null!, CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib2120.TestAsync(null!, run.Steps, library, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib2120.TestAsync(run.Context, null!, library, CancellationToken.None).AsTask());
    }

    [TestMethod]
    public async Task Run_TheBodyComesInThreeChunksAndTheFirstPauses_UnpausesAndReportsSixteenBytesPausedOnce()
    {
        FakeCurlEngine engine = EngineWhoseTransferEnds(CurlCode.Ok);
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 0));
        FeedPerforms(engine, ["first"], ["second", "third"]);
        int polls = 0;
        engine.Multi.Polling = () => polls++;

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("Received 16 bytes, paused 1 time\n", run.OutputText);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        CollectionAssert.AreEqual(new[] { CurlPause.Receive, CurlPause.Continue }, engine.Pauses);
        Assert.AreEqual(1, polls);
        Assert.AreEqual(TimeSpan.FromMilliseconds(5000), engine.CreatedEasies[0].Options.Transfer.Timeout);
        Assert.IsNull(engine.CreatedEasies[0].Options.Http.AcceptEncoding);
        Assert.AreEqual(1, engine.Multi.Removals);
        Assert.AreEqual(1, engine.DisposedEasyCount);
        Assert.AreEqual(1, engine.Multi.Disposals);
    }

    [TestMethod]
    public async Task Run_Case2121_AcceptsGzipAndExpectsOnlyAs()
    {
        FakeCurlEngine engine = EngineWhoseTransferEnds(CurlCode.Ok);
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 0));
        FeedPerforms(engine, ["AAAA"], ["AA"]);

        var (result, run) = await RunAsync(engine, 2121);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual("Received 6 bytes, paused 1 time\n", run.OutputText);
        Assert.AreEqual("gzip", engine.CreatedEasies[0].Options.Http.AcceptEncoding);
    }

    [TestMethod]
    [DataRow(2120, "", "firsx", 0)]
    [DataRow(2120, "firstsecondthird", "X", 16)]
    [DataRow(2121, "", "AB", 0)]
    public async Task WriteCallback_WithBytesOtherThanExpected_FailsWithoutCountingThem(int testNumber, string earlier, string wrong, int received)
    {
        FakeCurlEngine engine = EngineWhoseTransferEnds(CurlCode.WriteError);
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 0));
        List<long> answers = FeedPerforms(engine, earlier.Length == 0 ? [] : [earlier], [wrong]);

        var (_, run) = await RunAsync(engine, testNumber);

        Assert.AreEqual(WriteCallbackResult.Error, answers[^1]);
        StringAssert.Contains(run.OutputText, $"Failed with error 23 and {received} bytes");
    }

    [TestMethod]
    public async Task WriteCallback_WhilePaused_WritesItsComplaintAndFails()
    {
        FakeCurlEngine engine = EngineWhoseTransferEnds(CurlCode.WriteError);
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 0));
        List<long> answers = FeedPerforms(engine, ["first", "second"], []);

        var (_, run) = await RunAsync(engine);

        Assert.AreEqual(5, answers[0]);
        Assert.AreEqual(WriteCallbackResult.Error, answers[1]);
        Assert.AreEqual("write callback invoked while paused\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task WriteCallback_WhenPausingFails_FailsTheTransfer()
    {
        var engine = new FakeCurlEngine { Pausing = _ => CurlCode.BadFunctionArgument };
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 0);
        long answer = 0;
        engine.Multi.Performing = () => answer = engine.CreatedEasies[0].Options.Callbacks.Write!(Encoding.ASCII.GetBytes("first"));

        await RunAsync(engine);

        Assert.AreEqual(WriteCallbackResult.Error, answer);
    }

    [TestMethod]
    public async Task Run_ThePausedTransferIsNoLongerRunning_SaysSoAndEndsMajorBad()
    {
        FakeCurlEngine engine = EngineWhoseTransferEnds(CurlCode.Ok);
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 0);
        FeedPerforms(engine, ["first"]);

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, result.ExitCode);
        Assert.AreEqual("transfer paused and no longer running\nFailed with error 20 and 5 bytes, paused 1 time\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_UnpausingFails_SaysSoAndEndsWithThatCode()
    {
        var engine = new FakeCurlEngine { Pausing = pause => pause == CurlPause.Continue ? CurlCode.BadFunctionArgument : CurlCode.Ok };
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 1);
        FeedPerforms(engine, ["first"]);

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)CurlCode.BadFunctionArgument, result.ExitCode);
        Assert.AreEqual("easy_pause errored\nFailed with error 43 and 5 bytes, paused 1 time\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_PollingFails_SaysSoAndEndsMajorBad()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PerformResult = (CurlMultiCode.Ok, 1);
        engine.Multi.PollResult = (CurlMultiCode.BadHandle, 0);

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, result.ExitCode);
        Assert.AreEqual("multi_poll errored: 1\nFailed with error 20 and 0 bytes, paused 0 time\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_PerformFails_EndsWithTheMultiCodeBeforePolling()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.PerformResult = (CurlMultiCode.BadHandle, 0);
        int polls = 0;
        engine.Multi.Polling = () => polls++;

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        Assert.AreEqual(0, polls);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Run_NoDoneMessage_SaysTheMessageIsNotDone(bool messageOfAnotherType)
    {
        var engine = EngineWhoseTransferEnds(CurlCode.Ok);
        engine.Multi.DoneMessageType = messageOfAnotherType ? CurlMultiMessageType.None : CurlMultiMessageType.Done;
        engine.Multi.DoneResult = messageOfAnotherType ? CurlCode.Ok : null;

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, result.ExitCode);
        Assert.AreEqual("msg not DONE\nFailed with error 20 and 0 bytes, paused 0 time\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_TheTransferFails_PrintsItsResultAndTheFailureLine()
    {
        var (result, run) = await RunAsync(EngineWhoseTransferEnds(CurlCode.OperationTimedOut));

        Assert.AreEqual((int)CurlCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("transfer result: 28\nFailed with error 28 and 0 bytes, paused 0 time\n", run.OutputText);
    }

    [TestMethod]
    public async Task Run_OnACleanedUpLibrary_StopsAtEasyInit()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 2120, "http://x/");

        await Lib2120.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
        StringAssert.Contains(run.OutputText, "Failed with error");
    }

    [TestMethod]
    public async Task Run_WhenTheMultiInitFails_CleansUpTheEasyHandle()
    {
        var holder = new PortRun.LibraryHolder();
        FakeCurlEngine engine = PortRun.CleaningUpOnEasy(holder, 1);
        var run = new PortRun(engine, 2120, "http://x/");
        holder.Library = CurlGlobal.Init(engine);

        await Lib2120.TestAsync(run.Context, run.Steps, holder.Library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.Multi, run.Steps.Result);
        Assert.AreEqual(1, engine.DisposedEasyCount);
    }

    [TestMethod]
    public async Task Run_WhenTheAddFails_EndsMultiWithoutPerforming()
    {
        var engine = new FakeCurlEngine();
        engine.Multi.AddResult = CurlMultiCode.BadHandle;
        int performs = 0;
        engine.Multi.Performing = () => performs++;

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        Assert.AreEqual(0, performs);
    }
}
