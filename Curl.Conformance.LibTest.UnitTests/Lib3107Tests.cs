using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Global;
using Libcurl.Misc.ErrorText;

namespace Curl.Conformance.LibTest.UnitTests;

[TestClass]
public sealed class Lib3107Tests
{
    /// <summary>An engine whose multi handle sends an info-read notification (and an easy-done one the program ignores) in its first perform, then reads one done message.</summary>
    private static FakeCurlEngine EngineNotifying(bool notify = true)
    {
        var engine = new FakeCurlEngine();
        engine.Multi.DoneResult = CurlCode.Ok;
        if (notify)
        {
            engine.Multi.Performing = () =>
            {
                engine.Multi.Options.Notify!(CurlMultiNotification.EasyDone, engine.Multi.Added!);
                engine.Multi.Options.Notify!(CurlMultiNotification.InfoRead, engine.Multi.Added!);
            };
        }

        return engine;
    }

    private static async Task<(LibTestResult Result, PortRun Run)> RunAsync(FakeCurlEngine engine)
    {
        var run = new PortRun(engine, 3107, "http://x/3107");
        return (await new Lib3107().RunAsync(run.Context, CancellationToken.None), run);
    }

    [TestMethod]
    public async Task ProgramName_IsLib3107_AndNullArgumentsThrow()
    {
        await using CurlLibrary library = CurlGlobal.Init(new FakeCurlEngine());
        var run = new PortRun(new FakeCurlEngine(), 3107, "http://x/");

        Assert.AreEqual("lib3107", new Lib3107().ProgramName);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib3107.TestAsync(null!, run.Steps, library, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib3107.TestAsync(run.Context, null!, library, CancellationToken.None).AsTask());
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib3107.CheckAnswers(null!, run.Steps, 1, CurlMultiCode.Ok, CurlCode.Ok));
        Assert.ThrowsExactly<ArgumentNullException>(() => Lib3107.CheckAnswers(run.Context, null!, 1, CurlMultiCode.Ok, CurlCode.Ok));
    }

    [TestMethod]
    public async Task Run_TheNotifyCallbackIsHandedAnInternalHandleItCannotUse_EndsOk()
    {
        FakeCurlEngine engine = EngineNotifying();

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        CollectionAssert.AreEqual(new[] { CurlMultiNotification.InfoRead }, engine.Multi.Enabled);
        Assert.AreEqual(2, engine.CreatedEasies.Count, "the program's handle and the multi handle's internal one");
        Assert.AreEqual(2, engine.DisposedEasyCount);
    }

    [TestMethod]
    public async Task Run_TheTransferNeedsAPoll_PollsThenEndsOk()
    {
        FakeCurlEngine engine = EngineNotifying();
        int polls = 0;
        engine.Multi.Polling = () => polls++;
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 0));

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(1, polls);
    }

    [TestMethod]
    public async Task Run_WithoutANotification_SaysSoAndEndsMajorBad()
    {
        var (result, run) = await RunAsync(EngineNotifying(notify: false));

        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, result.ExitCode);
        Assert.AreEqual("no CURLMNOTIFY_INFO_READ notification\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_WhenTheNotificationCannotBeEnabled_SaysSoAndEndsMajorBad()
    {
        FakeCurlEngine engine = EngineNotifying();
        engine.Multi.EnableNotificationResult = CurlMultiCode.BadHandle;

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.MajorBad, result.ExitCode);
        Assert.AreEqual("curl_multi_notify_enable() failed\n", run.Error.ToString());
        Assert.AreEqual(0, engine.CreatedEasies.Count);
    }

    [TestMethod]
    public async Task Run_OnACleanedUpLibrary_StopsAtTheMultiInit()
    {
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var run = new PortRun(new FakeCurlEngine(), 3107, "http://x/");

        await Lib3107.TestAsync(run.Context, run.Steps, library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.Multi, run.Steps.Result);
    }

    [TestMethod]
    public async Task Run_WhenTheLibraryGoesAtTheMultiHandle_StopsAtTheEasyInit()
    {
        var holder = new PortRun.LibraryHolder();
        var engine = new FakeCurlEngine { CreatingMulti = () => PortRun.CleanUpWhen(holder, true) };
        var run = new PortRun(engine, 3107, "http://x/");
        holder.Library = CurlGlobal.Init(engine);

        await Lib3107.TestAsync(run.Context, run.Steps, holder.Library, CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
    }

    [TestMethod]
    public async Task Run_WhenTheAddFails_EndsMulti()
    {
        FakeCurlEngine engine = EngineNotifying();
        engine.Multi.AddResult = CurlMultiCode.BadHandle;

        var (result, _) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
    }

    [TestMethod]
    public async Task Run_WhenAPerformFails_SaysSoAndEndsMulti()
    {
        FakeCurlEngine engine = EngineNotifying();
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.BadHandle, 0));

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        Assert.AreEqual($"curl_multi failed, with code {(int)CurlMultiCode.BadHandle} ({CurlErrorText.Multi(CurlMultiCode.BadHandle)})\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task Run_WhenAPollFails_SaysSoAndEndsMulti()
    {
        FakeCurlEngine engine = EngineNotifying();
        engine.Multi.PerformResults.Enqueue((CurlMultiCode.Ok, 1));
        engine.Multi.PollResult = (CurlMultiCode.BadHandle, 0);

        var (result, run) = await RunAsync(engine);

        Assert.AreEqual((int)LibTestErrorCodes.Multi, result.ExitCode);
        StringAssert.StartsWith(run.Error.ToString(), "curl_multi failed, with code");
    }

    [TestMethod]
    [DataRow(1, CurlMultiCode.BadEasyHandle, CurlCode.BadFunctionArgument, null)]
    [DataRow(0, CurlMultiCode.BadEasyHandle, CurlCode.BadFunctionArgument, "no CURLMNOTIFY_INFO_READ notification\n")]
    [DataRow(1, CurlMultiCode.Ok, CurlCode.BadFunctionArgument, "curl_multi_remove_handle() returned 0\n")]
    [DataRow(1, CurlMultiCode.BadEasyHandle, CurlCode.Ok, "curl_easy_setopt() returned 0\n")]
    public void CheckAnswers_ReportsTheFirstAnswerThatIsNotTheInternalHandlesRefusal(int notified, CurlMultiCode multiAnswer, CurlCode easyAnswer, string? line)
    {
        var run = new PortRun(new FakeCurlEngine(), 3107, "http://x/");

        Lib3107.CheckAnswers(run.Context, run.Steps, notified, multiAnswer, easyAnswer);

        Assert.AreEqual(line ?? string.Empty, run.Error.ToString());
        Assert.AreEqual(line is null ? CurlCode.Ok : LibTestErrorCodes.MajorBad, run.Steps.Result);
    }
}
