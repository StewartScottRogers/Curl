using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins what a run does after skipping a transfer for an <c>--etag-save</c> file that cannot be created, when more
/// option groups follow <c>--next</c>: curl 8.22.0 leaves its URL list where it stopped, so the next group transfers
/// the skipped URL, with its output entry, <c>%{urlnum}</c> and <c>%{xfer_id}</c>, and never that group's own URLs
/// (measured 2026-11-29 on Windows with <c>Record-CurlExchange.ps1</c>, BL-6144 Notes).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerEtagSkippedTransferTests
{
    private const string Base = "http://127.0.0.1:18644/";

    private const string Report = "[%{url} %{urlnum} %{xfer_id}]";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem files = new();
    private readonly RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private string StandardOutputText => Encoding.ASCII.GetString(standardOutput.ToArray());

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    [TestMethod]
    public async Task RunAsync_SkippedTransferBeforeAnotherGroup_ThatGroupsOptionsTransferTheSkippedUrl()
    {
        int exitCode = await RunAsync(
            "-sS", "--etag-save", "nodir/x", "-H", "X-G: 1", "-o", "o1", Base + "a",
            "--next", "-sS", "-H", "X-G: 2", "-o", "o2", "-w", Report, Base + "b");

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("URLs", "/a", Paths());
        Diagnostics.Assert("stdout", $"[{Base}a 0 0]", StandardOutputText);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("/a", Paths());
        CollectionAssert.AreEqual(new[] { "X-G: 2" }, http.Contexts[0].Http!.Headers.ToArray());
        Assert.AreEqual($"[{Base}a 0 0]", StandardOutputText);
        Assert.AreEqual("/a", Encoding.ASCII.GetString(files.Written["o1"].ToArray()));
        Assert.IsFalse(files.Written.ContainsKey("o2"));
    }

    [TestMethod]
    public async Task RunAsync_SkippedTransferBeforeAGroupWithSeveralUrls_TransfersNoneOfThemAndNumbersOn()
    {
        int exitCode = await RunAsync(
            "-s", "-w", Report, Base + "a",
            "--next", "-s", "--etag-save", "nodir/x", Base + "b",
            "--next", "-s", "-w", Report, Base + "c", Base + "d",
            "--next", "-s", "-w", Report, Base + "e");

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("URLs", "/a,/b,/e", Paths());
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("/a,/b,/e", Paths());
        Assert.AreEqual($"/a[{Base}a 0 0]/b[{Base}b 1 1]/e[{Base}e 4 2]", StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_TwoGroupsSkippedInARow_TheThirdTransfersTheFirstUrl()
    {
        await RunAsync(
            "-s", "--etag-save", "nodir/x", Base + "a",
            "--next", "-s", "--etag-save", "nodir/x", Base + "b",
            "--next", "-s", "-w", Report, Base + "c",
            "--next", "-s", "-w", Report, Base + "d");

        Diagnostics.Assert("URLs", "/a,/d", Paths());
        Assert.AreEqual("/a,/d", Paths());
        Assert.AreEqual($"/a[{Base}a 0 0]/d[{Base}d 3 1]", StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_SkippedGlob_WarnsOnceAndTheNextGroupTakesTheUrlAsWritten()
    {
        await RunAsync(
            "--etag-save", "nodir/x", Base + "{a,b}",
            "--next", "-w", "%{url}", Base + "c");

        Diagnostics.Assert("transfers", 1, http.Contexts.Count);
        Diagnostics.Assert("warnings", 1, StandardErrorText.Split("Failed creating file").Length - 1);
        Assert.HasCount(1, http.Contexts);
        Assert.EndsWith(Base + "{a,b}", StandardOutputText);
        Assert.AreEqual(1, StandardErrorText.Split("Failed creating file").Length - 1);
    }

    [TestMethod]
    public async Task RunAsync_ParallelSkippedFirstBatchTransfer_TheNextGroupTransfersItWithoutItsOwnUpload()
    {
        int exitCode = await RunAsync(
            "--libcurl", "lc.c", "-Z", "-s", "--etag-save", "nodir/x", Base + "a",
            "--next", "-s", "-T", "nofile", Base + "b");

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("URLs", "/a", Paths());
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("/a", Paths());
        Assert.IsNull(http.Contexts[0].Upload);
        string source = Encoding.UTF8.GetString(files.Written["lc.c"].ToArray());
        Assert.Contains(Base + "a", source);
        Assert.DoesNotContain(Base + "b", source);
    }

    [TestMethod]
    public async Task RunAsync_ParallelSkippedTransferPastTheFirstBatch_TheNextGroupTransfersIt()
    {
        int exitCode = await RunAsync(
            "-Z", "--parallel-max", "1", "-s", Base + "1", Base + "2",
            "--next", "-s", "--etag-save", "nodir/x", Base + "a",
            "--next", "-s", Base + "b");

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("URLs", "/1,/2,/a", Paths());
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("/1,/2,/a", Paths());
    }

    private string Paths() => string.Join(",", http.Contexts.Select(context => context.Url.AbsolutePath));

    private async Task<int> RunAsync(params string[] arguments)
    {
        files.UnwritablePaths.Add("nodir/x");
        Diagnostics.Arrange("command line", string.Join(" ", arguments));
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher([http])),
            files,
            files,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: files);

        int exitCode = await runner.RunAsync(arguments);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Bytes("stdout", standardOutput.ToArray());
        Diagnostics.Bytes("stderr", standardError.ToArray());
        return exitCode;
    }
}
