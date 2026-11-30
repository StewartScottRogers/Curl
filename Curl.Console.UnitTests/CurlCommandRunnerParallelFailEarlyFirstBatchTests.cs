using System.Collections.Concurrent;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that <c>-Z --fail-early</c> still performs the first <c>--parallel-max</c> transfers when the first one
/// fails before the later ones have started: curl 8.22.0 adds them all to its multi handle before it performs any,
/// so each ends with its own connect result or is aborted with 42 (BL-6180, ADR-1523). Measured on curl 8.22.0
/// (Schannel) with refusing ports and loopback listeners that never reply.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelFailEarlyFirstBatchTests
{
    private const string Template = "n=%{urlnum} e=%{exitcode}\\n";

    private readonly TextWaitingStream standardOutput = new();

    private readonly TextWaitingStream standardError = new();

    private readonly ManualTimerTimeProvider clock = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_FirstTransferFailsAtOnce_AbortsTheConnectedOnesAndLetsTheConnectingOneEnd()
    {
        FailingAtOnceHandler http = new("/4", "/0", "/1");
        Task<int> run = RunAsync(http, "http://a/0", "http://a/1", "http://b/2", "http://c/3", "http://d/4");
        await Task.WhenAll(http.WhenStartedAsync("/2"), http.WhenStartedAsync("/3"), http.WhenStartedAsync("/4"));
        await standardOutput.WhenEndsWithAsync("n=1 e=7\n");

        clock.Advance(1000);
        await standardOutput.WhenEndsWithAsync("n=3 e=42\n");
        http.Fail("/4");
        int exitCode = await run;

        AssertRun(exitCode, "n=0 e=7\nn=1 e=7\nn=2 e=42\nn=3 e=42\nn=4 e=7\n");
    }

    [TestMethod]
    public async Task RunAsync_FirstTransferFailsAtOnceWithParallelMaxTwo_PerformsTheSecondAndNeverAddsTheThird()
    {
        FailingAtOnceHandler http = new(connectingPath: null, "/0");
        Task<int> run = RunAsync(http, "--parallel-max", "2", "http://a/0", "http://b/1", "http://c/2", "http://d/3");
        await http.WhenStartedAsync("/1");
        await standardOutput.WhenEndsWithAsync("n=0 e=7\n");

        clock.Advance(1000);
        int exitCode = await run;

        AssertRun(exitCode, "n=0 e=7\nn=1 e=42\nn=2 e=7\n");
        Assert.IsFalse(http.HasStarted("/2"));
    }

    [TestMethod]
    public async Task RunAsync_FirstTransferFailsAtOnce_AbortsOneWaitingForAnotherHostWithoutPerformingIt()
    {
        FailingAtOnceHandler http = new(connectingPath: null, "/0");
        Task<int> run = RunAsync(http, "http://a/0", "http://b/1", "http://b/2");
        await http.WhenStartedAsync("/1");
        await standardOutput.WhenEndsWithAsync("n=0 e=7\n");

        clock.Advance(1000);
        int exitCode = await run;

        AssertRun(exitCode, "n=0 e=7\nn=1 e=42\nn=2 e=42\n");
        Assert.IsFalse(http.HasStarted("/2"));
    }

    private static TransferResult Refused => TransferResult.Failure(CurlExitCode.CouldntConnect, "refused");

    private void AssertRun(int exitCode, string expectedStandardOutput)
    {
        Diagnostics.Act("stderr", standardError.Text);
        Diagnostics.Assert("exit code", 7, exitCode);
        Diagnostics.Diff("stdout", expectedStandardOutput, standardOutput.Text);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual(expectedStandardOutput, standardOutput.Text);
    }

    private Task<int> RunAsync(IProtocolHandler handler, params string[] urlsAndOptions)
    {
        InMemoryFileSystem fileSystem = new();
        string[] arguments = ["-Z", "--fail-early", "-s", "-w", Template, .. urlsAndOptions];
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));
        return new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([handler])),
                fileSystem,
                fileSystem,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: clock)
            .RunAsync(arguments)
            .WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>
    /// Refuses each of <paramref name="refusedAtOnce" /> before its first wait, and holds every other transfer
    /// until the test fails it or its token is cancelled; the one of <paramref name="connectingPath" /> reports
    /// that it is connecting first.
    /// </summary>
    private sealed class FailingAtOnceHandler(string? connectingPath, params string[] refusedAtOnce) : IProtocolHandler
    {
        private readonly ConcurrentDictionary<string, (TaskCompletionSource Started, TaskCompletionSource<TransferResult> Ending)> transfers = new();

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public Task WhenStartedAsync(string path) => Of(path).Started.Task.WaitAsync(TimeSpan.FromSeconds(30));

        public bool HasStarted(string path) => Of(path).Started.Task.IsCompleted;

        public void Fail(string path) => Of(path).Ending.SetResult(Refused);

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            string path = context.Url.AbsolutePath;
            if (path == connectingPath)
            {
                context.Events.ReportInfo("  Trying 127.0.0.2:80...");
            }

            (TaskCompletionSource started, TaskCompletionSource<TransferResult> ending) = Of(path);
            started.TrySetResult();
            return refusedAtOnce.Contains(path) ? Refused : await ending.Task.WaitAsync(context.CancellationToken);
        }

        private (TaskCompletionSource Started, TaskCompletionSource<TransferResult> Ending) Of(string path) =>
            transfers.GetOrAdd(
                path,
                _ => (
                    new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
                    new TaskCompletionSource<TransferResult>(TaskCreationOptions.RunContinuationsAsynchronously)));
    }
}
