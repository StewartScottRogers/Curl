using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins STD-614 (BL-7204, ADR-1901): when a later <c>--next</c> group names no URL, curl 8.24.0 performs nothing
/// under <c>-Z</c>, and without <c>-Z</c> never reaches that group after a failure that stopped the run.
/// </summary>
[TestClass]
public sealed class NextGroupWithoutUrlTests
{
    private const string NoUrlLines =
        "curl: (2) no URL specified\ncurl: try 'curl --help' or 'curl --manual' for more information\n";

    private const string FailedInitLine = "curl: (2) Failed initialization\n";

    private readonly InMemoryFileSystem files = new();

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly List<string> requested = [];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_ParallelRun_PerformsNothingAndFailsEachTransferAfterTheRefusal()
    {
        (int exitCode, string stdout, string stderr) = await RunAsync(
            "-sS", "-Z", "-w", "%{urlnum} %{xfer_id} %{conn_id}%{scheme} %{exitcode} %{errormsg} %{url_effective}\n",
            "http://h/{a,b}", "http://h/c", "--next", "-A", "x");

        Assert.AreEqual(2, exitCode);
        Assert.IsEmpty(requested);
        Assert.AreEqual(
            "0 0 -1 2 Failed initialization http://h/a\n0 1 -1 2 Failed initialization http://h/b\n1 2 -1 2 Failed initialization http://h/c\n",
            stdout);
        Assert.AreEqual(NoUrlLines + FailedInitLine + FailedInitLine + FailedInitLine, stderr);
    }

    [TestMethod]
    public async Task RunAsync_SilentParallelRun_PrintsOnlyTheRefusal()
    {
        (int exitCode, _, string stderr) = await RunAsync("-s", "-Z", "http://h/a", "--next", "-A", "x");

        Assert.AreEqual(2, exitCode);
        Assert.IsEmpty(requested);
        Assert.AreEqual(NoUrlLines, stderr);
    }

    [TestMethod]
    public async Task RunAsync_ParallelRunPastParallelMax_StillPerformsItsTransfers()
    {
        (int exitCode, _, _) = await RunAsync("-sS", "-Z", "--parallel-max", "1", "http://h/a", "http://h/b", "--next", "-A", "x");

        Assert.AreEqual(2, exitCode);
        Assert.IsNotEmpty(requested);
    }

    [TestMethod]
    [DataRow("-T", "-", DisplayName = "A -T upload")]
    [DataRow("-o", "a.out", DisplayName = "An output option left over")]
    public async Task RunAsync_ParallelRunWhoseEarlierGroupUploadsOrLeavesAnOutputOver_DoesNotFailItsTransfersUnperformed(
        string option, string value)
    {
        string[] extra = option == "-o" ? [option, value, option, "b.out"] : [option, value];

        (int exitCode, _, string stderr) = await RunAsync(["-sS", "-Z", .. extra, "http://h/a", "--next", "-A", "x"]);

        Assert.AreEqual(2, exitCode);
        Assert.DoesNotContain(FailedInitLine, stderr);
    }

    [TestMethod]
    public async Task RunAsync_ParallelRunWithABadGlob_FailsItAsOneTransfer()
    {
        (int exitCode, _, string stderr) = await RunAsync("-sS", "-Z", "http://h/{a", "--next", "-A", "x");

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual(NoUrlLines + FailedInitLine, stderr);
    }

    [TestMethod]
    public async Task RunAsync_FailEarlyStopsTheRun_ReportsNoRefusal()
    {
        (int exitCode, _, string stderr) = await RunAsync("-sS", "--fail-early", "http://h/refused", "--next", "-A", "x");

        Assert.AreEqual(7, exitCode);
        Assert.AreEqual("curl: (7) refused\n", stderr);
    }

    [TestMethod]
    public async Task RunAsync_FailEarlyWithNoFailure_ReportsTheRefusal()
    {
        (int exitCode, _, string stderr) = await RunAsync("-sS", "--fail-early", "http://h/a", "--next", "-A", "x");

        Assert.AreEqual(2, exitCode);
        Assert.AreSequenceEqual(new[] { "/a" }, requested);
        Assert.AreEqual(NoUrlLines, stderr);
    }

    [TestMethod]
    public async Task RunAsync_RequestMethodsConflictBeforeTheGroup_ReportsNoRefusal()
    {
        (int exitCode, _, string stderr) = await RunAsync("-sS", "-I", "-d", "c", "http://h/a", "--next", "-A", "x");

        Assert.AreEqual(2, exitCode);
        Assert.IsEmpty(requested);
        Assert.AreEqual(string.Empty, stderr);
    }

    private async Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(params string[] arguments)
    {
        RecordingProtocolHandler http = new("http", context =>
        {
            lock (requested)
            {
                requested.Add(context.Url.AbsolutePath);
            }

            return ValueTask.FromResult(context.Url.AbsolutePath == "/refused"
                ? TransferResult.Failure(CurlExitCode.CouldntConnect, "refused")
                : TransferResult.Success(0));
        });
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                outputPaths: files)
            .RunAsync(arguments);
        string stdout = Encoding.UTF8.GetString(standardOutput.ToArray());
        string stderr = Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("\n");
        Diagnostics.Act("exit code, stdout, stderr", $"{exitCode} [{stdout}] [{stderr}]");
        return (exitCode, stdout, stderr);
    }
}
