using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins the transfers with no URL a <c>-Z</c> run makes after a skipped <c>--etag-save</c> URL that globs to several
/// URLs has been taken over: their order, numbers and lines, what <c>--fail-early</c> and a <c>-D</c> file that cannot
/// be opened do to them, and that the <c>--libcurl</c> source holds none of them (curl 8.22.0, measured 2026-11-29 on
/// Windows, BL-6172 Notes).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelNoUrlTransferTests
{
    private const string Base = "http://127.0.0.1:18672/";

    private const string Values = "[%{url}|%{urlnum}|%{xfer_id}|%{conn_id}|%{exitcode}|%{errormsg}|%{scheme}|%{referer}]\n";

    private const string NoUrlSetLine = "curl: (3) No URL set\n";

    private const string WriteFailureLine = "curl: (23) Failed writing received data to disk/application\n";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly TextWaitingStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem files = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private string StandardOutputText => standardOutput.Text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    [TestMethod]
    public async Task RunAsync_ParallelSkippedGlobOfSeveralUrls_ReportsTheTransfersWithNoUrlAsTheyFail()
    {
        HeldTransferHandler http = new();
        Task<int> run = StartRunAsync(
            http,
            "--libcurl", "lc.c", "-Z", "-sS", "-e", "http://r/", "--etag-save", "nodir/x", "-w", "1" + Values, Base + "{a,a2}",
            "--next", "-sS", "-w", "2" + Values, Base + "b", Base + "c",
            "--next", "-sS", "--etag-save", "nodir/x", "-w", "[skipped]", Base + "d",
            "--next", "-sS", "-w", "3" + Values, Base + "e");
        string failures = "2[|0|1|-1|3|No URL set||]\n3[|0|2|-1|3|No URL set||]\n";
        await standardOutput.WhenEndsWithAsync("3[|0|2|-1|3|No URL set||]\n")
            .WaitAsync(Patience, TestContext.CancellationToken);
        await http.WhenStartedAsync("/{a,a2}").WaitAsync(Patience, TestContext.CancellationToken);

        http.Finish("/{a,a2}", "ok");
        int exitCode = await run.WaitAsync(Patience, TestContext.CancellationToken);

        string output = Uri.UnescapeDataString(StandardOutputText);
        AssertRun(3, NoUrlSetLine + NoUrlSetLine, exitCode);
        Assert.StartsWith(failures + "ok2[" + Base + "{a,a2}|0|0|", output);
        Assert.AreEqual("/{a,a2}", string.Join(",", http.Started));
        Assert.DoesNotContain("curl_easy_perform", Encoding.UTF8.GetString(files.Written["lc.c"].ToArray()));
    }

    [TestMethod]
    public async Task RunAsync_ParallelSkippedGlobAfterOtherTransfers_NumbersOnFromThem()
    {
        int exitCode = await RunAsync(
            "-Z", "--parallel-max", "1", "-s", Base + "1", Base + "2", Base + "3",
            "--next", "-s", "--etag-save", "nodir/x", Base + "{a,a2}",
            "--next", "-s", "-w", "2" + Values, Base + "b",
            "--next", "-s", "-w", "3" + Values, Base + "d");

        AssertRun(3, string.Empty, exitCode);
        Assert.EndsWith("2[|3|4|-1|3|No URL set||]\n3[|3|5|-1|3|No URL set||]\n", StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_ParallelSkippedGlobWithTheProgressMeter_CountsTheTransfersWithNoUrl()
    {
        int exitCode = await RunAsync(
            "-Z", "--etag-save", "nodir/x", Base + "{a,a2}",
            "--next", Base + "b",
            "--next", Base + "c");

        // The meter's final line: DL%, UL%, Dled, Uled, then Xfers - the taken transfer and both with no URL.
        string finalLine = StandardErrorText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)[^1];
        string transfers = finalLine.Split(' ', StringSplitOptions.RemoveEmptyEntries)[4];
        Diagnostics.Assert("exit code", 3, exitCode);
        Diagnostics.Assert("Xfers", "3", transfers);
        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("3", transfers);
        Assert.Contains(NoUrlSetLine, StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_ParallelFailEarlyPastParallelMax_PerformsOnlyTheFirstTransferWithNoUrl()
    {
        int exitCode = await RunAsync(
            "-Z", "--parallel-max", "1", "-sS", "--etag-save", "nodir/x", Base + "{a,a2}",
            "--next", "-sS", "--fail-early", "-w", "2" + Values, Base + "b",
            "--next", "-sS", "--fail-early", "-w", "3" + Values, Base + "c",
            "--next", "-sS", "--fail-early", "-w", "4" + Values, Base + "d");

        const string Skipped = "curl: (3) URL using bad/illegal format or missing URL\n";
        AssertRun(3, NoUrlSetLine + Skipped + Skipped, exitCode);
        Assert.EndsWith(
            "2[|0|1|-1|3|No URL set||]\n"
            + "3[|0|-1|-1|3|URL using bad/illegal format or missing URL||]\n"
            + "4[|0|-1|-1|3|URL using bad/illegal format or missing URL||]\n",
            StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_ParallelSkippedGlobHeaderFiles_ALaterGroupsIsTruncatedHoweverLowParallelMax()
    {
        files.Written["h"] = new MemoryStream("old"u8.ToArray());

        int exitCode = await RunAsync(
            "-Z", "--parallel-max", "1", "-s", "--etag-save", "nodir/x", Base + "{a,a2}",
            "--next", "-s", Base + "b",
            "--next", "-s", "-D", "h", Base + "c");

        AssertRun(3, string.Empty, exitCode);
        Assert.IsEmpty(files.Written["h"].ToArray());
    }

    [TestMethod]
    [DataRow(new string[0], DisplayName = "in the first batch")]
    [DataRow(new[] { "-s", "http://127.0.0.1:18672/1", "--next" }, DisplayName = "past the first batch")]
    public async Task RunAsync_ParallelSkippedGlobUnopenableHeaderFile_PerformsNoTransferWithNoUrlAndExits23(string[] before)
    {
        files.UnwritablePaths.Add("nodir/h");

        int exitCode = await RunAsync(
        [
            "-Z", "--parallel-max", "1", .. before,
            "-sS", "--etag-save", "nodir/x", Base + "{a,a2}",
            "--next", "-sS", "-w", "2" + Values, Base + "b",
            "--next", "-sS", "-D", "nodir/h", "-w", "3" + Values, Base + "c",
            "--next", "-sS", "-D", "never.txt", "-w", "never", Base + "d",
        ]);

        Diagnostics.Assert("exit code", 23, exitCode);
        Assert.AreEqual(23, exitCode);
        Assert.Contains("|-1|-1|23|Failed writing received data to disk/application||]\n3[", StandardOutputText);
        Assert.Contains("curl: Failed to open nodir/h\n", StandardErrorText);
        Assert.EndsWith(WriteFailureLine + WriteFailureLine, StandardErrorText);
        Assert.DoesNotContain("No URL set", StandardErrorText);
        Assert.DoesNotContain("never", StandardOutputText);
        Assert.IsFalse(files.Written.ContainsKey("never.txt"));
    }

    [TestMethod]
    public async Task RunAsync_ParallelSkippedGlobAfterTheRunHasEnded_AddsNoTransferWithNoUrl()
    {
        files.UnreadablePaths.Add("nofile");

        // The taking transfer, past the first batch, cannot open the skipped URL's -T file, which ends the run.
        int exitCode = await RunAsync(
            "-Z", "--parallel-max", "1", "-s", Base + "1", Base + "2",
            "--next", "-s", "--etag-save", "nodir/x", "-T", "nofile", Base + "{a,a2}",
            "--next", "-s", "-w", "[%{errormsg}]", Base + "b");

        Diagnostics.Assert("exit code", 26, exitCode);
        Assert.AreEqual(26, exitCode);
        Assert.DoesNotContain("No URL set", StandardOutputText);
    }

    private void AssertRun(int expectedExitCode, string expectedStandardError, int exitCode)
    {
        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Assert("exit code", expectedExitCode, exitCode);
        Diagnostics.Assert("stderr", expectedStandardError, StandardErrorText);
        Diagnostics.Act("stdout", StandardOutputText);
        Assert.AreEqual(expectedExitCode, exitCode);
        Assert.AreEqual(expectedStandardError, StandardErrorText);
    }

    private Task<int> RunAsync(params string[] arguments) =>
        StartRunAsync(RecordingProtocolHandler.WritingPath("http"), arguments).WaitAsync(Patience, TestContext.CancellationToken);

    private Task<int> StartRunAsync(IProtocolHandler handler, params string[] arguments)
    {
        files.UnwritablePaths.Add("nodir/x");
        Diagnostics.Arrange("command line", string.Join(" ", arguments));
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher([handler])),
            files,
            files,
            standardOutput,
            standardError,
            new MemoryStream(),
            writesProgressMeter: true,
            runsOnWindows: false,
            outputPaths: files);

        return runner.RunAsync(arguments);
    }
}
