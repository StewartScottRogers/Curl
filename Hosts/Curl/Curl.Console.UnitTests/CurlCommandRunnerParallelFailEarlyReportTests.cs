using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins which transfers <c>-Z --fail-early</c> reports when a failure ends the run before the later URLs
/// start, and with which <c>-w</c> values: the running ones and the one transfer past
/// <c>--parallel-max</c> that curl has set up and never added, no later one (BL-6163, ADR-1515). Measured on
/// curl 8.22.0 (Schannel) against a refusing port.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelFailEarlyReportTests
{
    private const string Template = "x=%{xfer_id} c=%{conn_id} n=%{urlnum} e=%{exitcode} s=[%{scheme}]\\n";

    private const string CouldNotConnect = "Failed to connect to 127.0.0.1:1 after 0 ms: Could not connect to server";

    private readonly TextWaitingStream standardOutput = new();

    private readonly TextWaitingStream standardError = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_ParallelMaxOne_ReportsOnlyTheOneTransferSetUpPastIt()
    {
        HeldTransferHandler http = new();

        Task<int> run = RunAsync(
            http,
            ["-Z", "--fail-early", "--parallel-max", "1", "-s", "-w", Template, "http://h/1", "http://h/2", "http://h/3", "http://h/4"]);
        await http.WhenStartedAsync("/1");
        http.Fail("/1", CurlExitCode.CouldntConnect, CouldNotConnect);

        int exitCode = await run;
        AssertRun(exitCode, "x=0 c=0 n=0 e=7 s=[http]\nx=-1 c=-1 n=1 e=7 s=[]\n", http, "/1");
    }

    [TestMethod]
    public async Task RunAsync_ParallelMaxTwoAndFiveUrls_ReportsTheRunningTwoAndOneMore()
    {
        HeldTransferHandler http = new(observesCancellation: false);

        Task<int> run = RunAsync(
            http,
            ["-Z", "--fail-early", "--parallel-max", "2", "-s", "-w", Template, "http://h/1", "http://h/2", "http://h/3", "http://h/4", "http://h/5"],
            new ManualTimerTimeProvider());
        await http.WhenStartedAsync("/1");
        http.Fail("/1", CurlExitCode.CouldntConnect, CouldNotConnect);

        // The second waited for the host's first transfer, whose failure lets it connect, as curl 8.22.0 does.
        await http.WhenStartedAsync("/2");
        http.Fail("/2", CurlExitCode.CouldntConnect, CouldNotConnect);

        int exitCode = await run;
        AssertRun(
            exitCode,
            "x=0 c=0 n=0 e=7 s=[http]\nx=1 c=1 n=1 e=7 s=[http]\nx=-1 c=-1 n=2 e=7 s=[]\n",
            http,
            "/1,/2");
    }

    [TestMethod]
    public async Task RunAsync_TwoTransfersWaitingForTheFailedOnesHost_PerformsAndReportsThemInUrlOrder()
    {
        HeldTransferHandler http = new(observesCancellation: false);

        Task<int> run = RunAsync(
            http,
            ["-Z", "--fail-early", "--parallel-max", "3", "-s", "-w", Template, "http://h/1", "http://h/2", "http://h/3", "http://h/4", "http://h/5"],
            new ManualTimerTimeProvider());
        await http.WhenStartedAsync("/1");
        http.Fail("/1", CurlExitCode.CouldntConnect, CouldNotConnect);
        await Task.WhenAll(http.WhenStartedAsync("/2"), http.WhenStartedAsync("/3"));
        http.Fail("/2", CurlExitCode.CouldntConnect, CouldNotConnect);
        await standardOutput.WhenEndsWithAsync("x=1 c=1 n=1 e=7 s=[http]\n");
        http.Fail("/3", CurlExitCode.CouldntConnect, CouldNotConnect);

        int exitCode = await run;
        AssertRun(
            exitCode,
            "x=0 c=0 n=0 e=7 s=[http]\nx=1 c=1 n=1 e=7 s=[http]\nx=2 c=2 n=2 e=7 s=[http]\nx=-1 c=-1 n=3 e=7 s=[]\n",
            http,
            "/1,/2,/3");
        CollectionAssert.AreEqual(new[] { "/1", "/2", "/3" }, http.Started.ToArray());
    }

    [TestMethod]
    public async Task RunAsync_TheTransferSetUpIsInALaterNextGroup_ReportsItWithItsGroupsTemplate()
    {
        HeldTransferHandler http = new();

        Task<int> run = RunAsync(
            http,
            ["-Z", "--fail-early", "--parallel-max", "1", "-s", "-w", Template, "http://h/1", "--next", "-s", "-w", "g2 " + Template, "http://h/2", "http://h/3"]);
        await http.WhenStartedAsync("/1");
        http.Fail("/1", CurlExitCode.CouldntConnect, CouldNotConnect);

        int exitCode = await run;
        AssertRun(exitCode, "x=0 c=0 n=0 e=7 s=[http]\ng2 x=-1 c=-1 n=1 e=7 s=[]\n", http, "/1");
    }

    [TestMethod]
    public async Task RunAsync_TheTransferSetUpIsAGlobsSecondMatch_ReportsNoLaterMatchOrUrl()
    {
        HeldTransferHandler http = new();

        Task<int> run = RunAsync(
            http,
            ["-Z", "--fail-early", "--parallel-max", "1", "-s", "-w", Template, "http://h/[1-4]", "http://h/z"]);
        await http.WhenStartedAsync("/1");
        http.Fail("/1", CurlExitCode.CouldntConnect, CouldNotConnect);

        int exitCode = await run;
        AssertRun(exitCode, "x=0 c=0 n=0 e=7 s=[http]\nx=-1 c=-1 n=0 e=7 s=[]\n", http, "/1");
    }

    // Measured with curl 8.24.0: a URL typed without a scheme has no %{url_effective} on this line (BL-7687).
    [TestMethod]
    [DataRow("u2.invalid/2", "ue=[]", "uh=[]", DisplayName = "no scheme")]
    [DataRow("http://u2.invalid/2", "ue=[http://u2.invalid/2]", "uh=[u2.invalid]", DisplayName = "scheme typed")]
    public async Task RunAsync_TheTransferSetUp_PrintsItsUrlAsGivenItsOutputFileAndNoReferer(string url, string effective, string host)
    {
        HeldTransferHandler http = new();
        const string UrlTemplate =
            "%{urlnum} u=[%{url}] ue=[%{url_effective}] f=[%{filename_effective}] ref=[%{referer}] us=[%{url.scheme}] uh=[%{urle.host}] m=[%{errormsg}]\\n";

        Task<int> run = RunAsync(
            http,
            ["-Z", "--fail-early", "--parallel-max", "1", "-s", "-e", "http://r/", "-w", UrlTemplate, "-o", "a.out", "http://h/1", "-o", "b.out", url]);
        await http.WhenStartedAsync("/1");
        http.Fail("/1", CurlExitCode.CouldntConnect, CouldNotConnect);

        int exitCode = await run;
        string skipped = $"1 u=[{url}] {effective} f=[b.out] ref=[] us=[http] {host} m=[Could not connect to server]\n";
        string actual = Lf(standardOutput.Text);
        Diagnostics.Diff("last line", skipped, actual[(actual.IndexOf('\n', StringComparison.Ordinal) + 1)..]);
        Assert.AreEqual(7, exitCode);
        Assert.EndsWith("\n" + skipped, actual);
    }

    private void AssertRun(int exitCode, string expectedStandardOutput, HeldTransferHandler http, string expectedStarted)
    {
        string started = string.Join(',', http.Started.ToArray().OrderBy(path => path, StringComparer.Ordinal));
        Diagnostics.Assert("exit code", 7, exitCode);
        Diagnostics.Diff("stdout", expectedStandardOutput, Lf(standardOutput.Text));
        Diagnostics.Assert("started paths (sorted)", expectedStarted, started);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual(expectedStandardOutput, Lf(standardOutput.Text));
        Assert.AreEqual(expectedStarted, started);
    }

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>Runs <paramref name="arguments" /> as on Windows through <paramref name="handler" /> alone.</summary>
    private async Task<int> RunAsync(IProtocolHandler handler, string[] arguments, TimeProvider? timeProvider = null)
    {
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));
        InMemoryFileSystem fileSystem = new();
        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                    _ => new TransferDispatch(new ProtocolDispatcher([handler])),
                    fileSystem,
                    fileSystem,
                    standardOutput,
                    standardError,
                    new MemoryStream(),
                    runsOnWindows: true,
                    timeProvider: timeProvider)
                .RunAsync(arguments);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("stdout", Lf(standardOutput.Text));
        Diagnostics.Act("stderr", Lf(standardError.Text));
        return exitCode;
    }
}
