using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins where a <c>-Z</c> run writes the <c>--etag-save</c> skip warning of a transfer past its first batch: once the
/// transfer before it has started, ahead of the failure lines of the transfers then running (curl 8.22.0, measured
/// 2026-11-29 on Windows, BL-6166 Notes).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelEtagSaveSkipOrderTests
{
    private const string Base = "http://127.0.0.1:18657/";

    private const string FailureLine = "curl: (7) refused\n";

    private const string SkipWarning = "Warning: Failed creating file for saving etags: \"nodir/x\". Skip this transfer\n";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly TextWaitingStream standardError = new();
    private readonly InMemoryFileSystem files = new();
    private readonly HeldTransferHandler http = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private string StandardErrorText => standardError.Text.Replace("\r\n", "\n", StringComparison.Ordinal);

    [TestMethod]
    public async Task RunAsync_ParallelMax1SkipPastTheFirstBatch_WarnsBeforeTheLastRunningTransferFails()
    {
        Task<int> run = StartRunAsync(
            "-Z", "--no-progress-meter", "--parallel-max", "1", Base + "a", Base + "b", Base + "c",
            "--next", "--etag-save", "nodir/x", Base + "d");

        await FailAsync("/a");
        await FailAsync("/b");
        await WaitForStandardErrorAsync(SkipWarning);
        await FailAsync("/c");
        int exitCode = await run.WaitAsync(Patience, TestContext.CancellationToken);

        AssertRun(FailureLine + FailureLine + SkipWarning + FailureLine, exitCode);
        Assert.AreEqual("/a,/b,/c", string.Join(",", http.Started));
    }

    [TestMethod]
    public async Task RunAsync_ParallelMax2SkipPastTheFirstBatch_WarnsOnceTheTransferBeforeItHasStarted()
    {
        Task<int> run = StartRunAsync(
            "-Z", "--no-progress-meter", "--parallel-max", "2", Base + "a", Base + "b", Base + "c", Base + "d",
            "--next", "--etag-save", "nodir/x", Base + "e");

        await FailAsync("/a");
        await FailAsync("/b");
        await WaitForStandardErrorAsync(SkipWarning);
        await FailAsync("/c");
        await FailAsync("/d");
        int exitCode = await run.WaitAsync(Patience, TestContext.CancellationToken);

        AssertRun(FailureLine + FailureLine + SkipWarning + FailureLine + FailureLine, exitCode);
        Assert.AreEqual(4, http.Started.Count);
    }

    [TestMethod]
    public async Task RunAsync_ParallelTransfersFailingAtOnce_WarnsBeforeTheLastRunningTransferFails()
    {
        int exitCode = await StartRunAsync(
            RecordingProtocolHandler.Failing("http", CurlExitCode.CouldntConnect, "refused"),
            "-Z", "--no-progress-meter", "--parallel-max", "1", Base + "a", Base + "b", Base + "c",
            "--next", "--etag-save", "nodir/x", Base + "d").WaitAsync(Patience, TestContext.CancellationToken);

        AssertRun(FailureLine + FailureLine + SkipWarning + FailureLine, exitCode);
    }

    [TestMethod]
    [DataRow("2", 3, 1)]
    [DataRow("2", 4, 2)]
    [DataRow("2", 6, 4)]
    [DataRow("3", 3, 0)]
    [DataRow("3", 6, 3)]
    public async Task RunAsync_ParallelMaxAbove1TransfersFailingAtOnce_WarnsAfterAsManyFailuresAsCurlWrites(
        string parallelMax,
        int urlsBeforeNext,
        int failuresBeforeWarning)
    {
        string[] arguments =
        [
            "-Z", "--no-progress-meter", "--parallel-max", parallelMax,
            .. Enumerable.Range(1, urlsBeforeNext).Select(number => Base + number),
            "--next", "--etag-save", "nodir/x", Base + "e",
        ];

        int exitCode = await StartRunAsync(
            RecordingProtocolHandler.Failing("http", CurlExitCode.CouldntConnect, "refused"),
            arguments).WaitAsync(Patience, TestContext.CancellationToken);

        string expected = string.Concat(Enumerable.Repeat(FailureLine, failuresBeforeWarning))
            + SkipWarning
            + string.Concat(Enumerable.Repeat(FailureLine, urlsBeforeNext - failuresBeforeWarning));
        AssertRun(expected, exitCode);
    }

    private async Task FailAsync(string path)
    {
        await http.WhenStartedAsync(path).WaitAsync(Patience, TestContext.CancellationToken);
        http.Fail(path, CurlExitCode.CouldntConnect, "refused");
    }

    private Task WaitForStandardErrorAsync(string line) =>
        standardError.WhenEndsWithAsync(line.TrimEnd('\n') + Environment.NewLine).WaitAsync(Patience, TestContext.CancellationToken);

    private void AssertRun(string expected, int exitCode)
    {
        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Assert("exit code", 7, exitCode);
        Diagnostics.Assert("stderr", expected, StandardErrorText);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual(expected, StandardErrorText);
    }

    private Task<int> StartRunAsync(params string[] arguments) => StartRunAsync(http, arguments);

    private Task<int> StartRunAsync(IProtocolHandler handler, params string[] arguments)
    {
        files.UnwritablePaths.Add("nodir/x");
        Diagnostics.Arrange("command line", string.Join(" ", arguments));
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher([handler])),
            files,
            files,
            new MemoryStream(),
            standardError,
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: files);

        return runner.RunAsync(arguments);
    }
}
