using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins BL-7321 (ADR-1911): when a later <c>--next</c> group mixes <c>-d</c> with <c>-I</c> or <c>--no-head</c>, curl
/// 8.24.0 performs nothing under <c>-Z</c> and fails each earlier transfer after the warning; past <c>--parallel-max</c>
/// (BL-7328, ADR-1930) it performs all but the last that many and aborts those.
/// </summary>
[TestClass]
public sealed class NextGroupMethodConflictTests
{
    private const string HeadWarningLines =
        "Warning: You can only select one HTTP request method! You asked for both POST \n"
        + "Warning: (-d, --data) and HEAD (-I, --head).\n";

    private const string FailedInitLine = "curl: (2) Failed initialization\n";

    private readonly InMemoryFileSystem files = new();

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly List<string> requested = [];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_ParallelRun_PerformsNothingAndFailsEachEarlierTransfer()
    {
        (int exitCode, string stdout, string stderr) = await RunAsync(
            "-Z", "-w", "%{exitcode} %{urlnum} %{xfer_id} %{conn_id}\n", "http://h/a", "http://h/b",
            "--next", "-I", "-d", "c", "http://h/c", "--next", "http://h/d");

        Assert.AreEqual(2, exitCode);
        Assert.IsEmpty(requested);
        Assert.AreEqual("2 0 0 -1\n2 1 1 -1\n", stdout);
        Assert.AreEqual(HeadWarningLines + FailedInitLine + FailedInitLine, stderr);
    }

    [TestMethod]
    [DataRow("-sS", FailedInitLine, DisplayName = "-sS drops the warning")]
    [DataRow("-s", "", DisplayName = "-s drops every line")]
    public async Task RunAsync_SilentParallelRun_DropsTheWarning(string silence, string expected)
    {
        (int exitCode, _, string stderr) = await RunAsync(silence, "-Z", "http://h/a", "--next", "-I", "-d", "c", "http://h/b");

        Assert.AreEqual(2, exitCode);
        Assert.IsEmpty(requested);
        Assert.AreEqual(expected, stderr);
    }

    [TestMethod]
    public async Task RunAsync_ConflictBeforeAGroupWithoutAUrl_ReportsOnlyTheConflict()
    {
        (int exitCode, _, string stderr) = await RunAsync(
            "-sS", "-Z", "http://h/a", "--next", "-I", "-d", "c", "http://h/b", "--next", "-A", "x");

        Assert.AreEqual(2, exitCode);
        Assert.IsEmpty(requested);
        Assert.AreEqual(FailedInitLine, stderr);
    }

    // Measured on curl 8.24.0 (Windows): with more transfers than --parallel-max, the last that many are aborted.
    [TestMethod]
    [DataRow("1", new[] { "http://h/a", "http://h/b" }, 1, DisplayName = "Two URLs, --parallel-max 1")]
    [DataRow("2", new[] { "http://h/a", "http://h/b", "http://h/d" }, 1, DisplayName = "Three URLs, --parallel-max 2")]
    [DataRow("2", new[] { "http://h/{a,b,d,e,f}" }, 3, DisplayName = "A glob of five, --parallel-max 2")]
    public async Task RunAsync_ParallelRunPastParallelMax_AbortsTheLastParallelMaxTransfers(string parallelMax, string[] urls, int performed)
    {
        (int exitCode, string stdout, string stderr) = await RunAsync(
            ["-Z", "--no-progress-meter", "--parallel-max", parallelMax, "-w", "%{exitcode} %{xfer_id} %{num_connects}\n", .. urls, "--next", "-I", "-d", "c", "http://h/c"]);

        int aborted = int.Parse(parallelMax, System.Globalization.CultureInfo.InvariantCulture);
        Assert.AreEqual(2, exitCode);
        Assert.HasCount(performed, requested);
        string[] lines = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.HasCount(performed + aborted, lines);
        Assert.AreSequenceEqual(
            Enumerable.Range(performed, aborted).Select(id => $"42 {id} 1"),
            lines.Skip(performed));
        Assert.AreEqual(
            HeadWarningLines + string.Concat(Enumerable.Repeat("curl: (42) Transfer aborted due to critical error in another transfer\n", aborted)),
            stderr);
    }

    [TestMethod]
    public async Task RunAsync_RefusedGroupWithoutAUrlPastParallelMax_AbortsTheLastTransfer()
    {
        (int exitCode, _, string stderr) = await RunAsync(
            "-sS", "-Z", "--parallel-max", "1", "http://h/a", "http://h/b", "--next", "-A", "x");

        Assert.AreEqual(2, exitCode);
        Assert.AreSequenceEqual(new[] { "/a" }, requested);
        StringAssert.EndsWith(stderr, "curl: (42) Transfer aborted due to critical error in another transfer\n");
        StringAssert.Contains(stderr, "no URL specified");
    }

    [TestMethod]
    public async Task RunAsync_ParallelRunWhoseFirstGroupConflicts_PerformsNothingAndExitsTwo()
    {
        (int exitCode, _, string stderr) = await RunAsync("-Z", "--no-progress-meter", "-I", "-d", "c", "http://h/a");

        Assert.AreEqual(2, exitCode);
        Assert.IsEmpty(requested);
        Assert.AreEqual(HeadWarningLines, stderr);
    }

    [TestMethod]
    public async Task RunAsync_RunWithoutParallel_PerformsTheEarlierTransfers()
    {
        (int exitCode, _, _) = await RunAsync("-sS", "http://h/a", "--next", "-I", "-d", "c", "http://h/b");

        Assert.AreEqual(2, exitCode);
        Assert.AreSequenceEqual(new[] { "/a" }, requested);
    }

    // Measured on curl 8.24.0 (Windows): the line feed of -w stays one once a refused transfer's output was stdout's.
    [TestMethod]
    [DataRow(false, "2\r\n", DisplayName = "Body to a file: text mode")]
    [DataRow(true, "2\n", DisplayName = "Body to standard output: binary mode")]
    public async Task RunAsync_OnWindows_WritesTheWriteOutLineFeedAsStandardOutputWasLeft(bool toStandardOutput, string expected)
    {
        string[] output = toStandardOutput ? [] : ["-o", "a.out"];

        (int exitCode, string stdout, _) = await RunAsync(
            runsOnWindows: true, ["-s", "-Z", "-w", "%{exitcode}\n", .. output, "http://h/a", "--next", "-I", "-d", "c", "http://h/b"]);

        Assert.AreEqual(2, exitCode);
        Assert.AreEqual(expected, stdout);
    }

    private Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(params string[] arguments) =>
        RunAsync(runsOnWindows: false, arguments);

    private async Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(bool runsOnWindows, string[] arguments)
    {
        RecordingProtocolHandler http = new("http", context =>
        {
            lock (requested)
            {
                requested.Add(context.Url.AbsolutePath);
            }

            return ValueTask.FromResult(TransferResult.Success(0));
        });
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: runsOnWindows,
                outputPaths: files)
            .RunAsync(arguments);
        string stdout = Encoding.UTF8.GetString(standardOutput.ToArray());
        string stderr = Encoding.UTF8.GetString(standardError.ToArray()).ReplaceLineEndings("\n");
        Diagnostics.Act("exit code, stdout, stderr", $"{exitCode} [{stdout}] [{stderr}]");
        return (exitCode, stdout, stderr);
    }
}
