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

    private bool runsOnWindows;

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

    [TestMethod]
    public async Task RunAsync_SkippedGlobOfSeveralUrls_TheNextGroupAlsoFailsATransferWithNoUrl()
    {
        int exitCode = await RunAsync(
            "--libcurl", "lc.c", "-sS", "--etag-save", "nodir/x", "-H", "X-G: 1", "-w", "1[%{url}]\n", Base + "{a,a2}",
            "--next", "-sS", "-H", "X-G: 2", "-w", "2[%{url} %{urlnum} %{xfer_id}]\n", Base + "b", Base + "c");

        Diagnostics.Assert("exit code", 3, exitCode);
        Diagnostics.Assert("transfers", 1, http.Contexts.Count);
        Assert.AreEqual(3, exitCode);
        Assert.HasCount(1, http.Contexts);
        CollectionAssert.AreEqual(new[] { "X-G: 2" }, http.Contexts[0].Http!.Headers.ToArray());
        Assert.AreEqual($"/{{a,a2}}2[{Base}{{a,a2}} 0 0]\n2[ 0 0]\n", StandardOutputText);
        Assert.AreEqual("curl: (3) URL using bad/illegal format or missing URL\n", StandardErrorText);
        string source = LibcurlSource();
        Assert.AreEqual(2, Occurrences(source, PerformLine));
        Assert.Contains($"{PerformLine}\n\n\n{PerformLine}\n\n  curl_easy_cleanup(curl);\n", source);
    }

    [TestMethod]
    public async Task RunAsync_SkippedGlobWithGroupsAfterTheTakingOne_EachGetsATransferWithNoUrl()
    {
        const string Values = "[%{url}|%{urlnum}|%{xfer_id}|%{conn_id}|%{exitcode}|%{scheme}|%{referer}]";

        int exitCode = await RunAsync(
            "--libcurl", "lc.c", "-sS", Base + "x",
            "--next", "-sS", "--etag-save", "nodir/x", Base + "[1-3]",
            "--next", "-sS", "-w", "%{urlnum};", Base + "b",
            "--next", "-sS", "-e", "http://r/", "-w", Values, Base + "d",
            "--next", "-sS", "--etag-save", "nodir/x", "-w", "[skipped]", Base + "e",
            "--next", "-s", "-w", Values, Base + "f");

        Diagnostics.Assert("exit code", 3, exitCode);
        Diagnostics.Assert("transfers", 2, http.Contexts.Count);
        Assert.AreEqual(3, exitCode);
        Assert.HasCount(2, http.Contexts);
        Assert.AreEqual("/x/[1-3]1;1;[|1|0|-1|3||][|1|0|-1|3||]", StandardOutputText);
        Assert.AreEqual(3, Occurrences(StandardErrorText, "curl: (3) "));
        Assert.AreEqual(5, Occurrences(LibcurlSource(), PerformLine));
    }

    [TestMethod]
    public async Task RunAsync_SkippedGlobUnderFailEarly_OnlyTheFirstTransferWithNoUrlIsPerformed()
    {
        int exitCode = await RunAsync(
            "--libcurl", "lc.c", "-sS", "--fail-early", "--etag-save", "nodir/x", Base + "{a,b}",
            "--next", "-sS", "-w", "[%{xfer_id}]", Base + "c",
            "--next", "-sS", "-w", "[%{xfer_id}]", Base + "d");

        Diagnostics.Assert("exit code", 3, exitCode);
        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("/{a,b}[0][0][-1]", StandardOutputText);
        Assert.AreEqual(2, Occurrences(LibcurlSource(), PerformLine));
    }

    [TestMethod]
    public async Task RunAsync_SkippedGlobOnWindows_TheTakingTransfersWriteOutStaysInTextMode()
    {
        runsOnWindows = true;

        await RunAsync(
            "--etag-save", "nodir/x", "-o", "o1", Base + "{a,b}",
            "--next", "-s", "-w", "%{exitcode}\n", Base + "c",
            "--next", "-s", Base + "d");

        Diagnostics.Assert("stdout", "0\r\n3\r\n", StandardOutputText);
        Assert.AreEqual("0\r\n3\r\n", StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_SkippedGlobWithHeaderFileInALaterGroup_TheExistingFileIsLeftEmpty()
    {
        files.ExistingContent["hdr.txt"] = "OLD\n"u8.ToArray();

        int exitCode = await RunAsync(
            "--etag-save", "nodir/x", Base + "{a,a2}", "--next", "-s", Base + "b",
            "--next", "-s", "-D", "hdr.txt", Base + "d");

        Diagnostics.Assert("exit code", 3, exitCode);
        Diagnostics.Assert("hdr.txt length", 0, files.Written["hdr.txt"].ToArray().Length);
        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("/{a,a2}", Uri.UnescapeDataString(Paths()));
        Assert.AreEqual(0, files.Written["hdr.txt"].ToArray().Length);
    }

    [TestMethod]
    public async Task RunAsync_SkippedGlobHeaderFiles_TheTakingGroupAppendsAndALaterGroupTruncates()
    {
        // The in-memory file system keeps a file's old content only when it is opened to append.
        files.ExistingContent["taking.txt"] = "OLD"u8.ToArray();
        files.ExistingContent["later.txt"] = "OLD"u8.ToArray();

        await RunAsync(
            "--etag-save", "nodir/x", Base + "{a,b}",
            "--next", "-s", "-D", "taking.txt", Base + "c",
            "--next", "-s", "--fail-early", "-D", "later.txt", Base + "d",
            "--next", "-s", "--etag-save", "nodir/x", "-D", "skipped.txt", Base + "e",
            "--next", "-s", "-D", "-", Base + "f");

        Diagnostics.Bytes("taking.txt", files.Written["taking.txt"].ToArray());
        Diagnostics.Bytes("later.txt", files.Written["later.txt"].ToArray());
        CollectionAssert.AreEqual("OLD"u8.ToArray(), files.Written["taking.txt"].ToArray());
        Assert.AreEqual(0, files.Written["later.txt"].ToArray().Length);
        Assert.IsFalse(files.Written.ContainsKey("skipped.txt"));
        Assert.IsFalse(files.Written.ContainsKey("-"));
    }

    [TestMethod]
    [DataRow("nodir/h", false, "curl: Failed to open nodir/h")]
    [DataRow("blocked/h", true, "curl: Error creating directory blocked")]
    public async Task RunAsync_SkippedGlobUnopenableHeaderFile_EndsEveryTransferSetUpWithExit23(
        string headerFile, bool createDirectories, string firstLine)
    {
        files.UnwritablePaths.Add("nodir/h");
        files.UncreatableDirectories.Add("blocked");

        int exitCode = await RunAsync(
            "--libcurl", "lc.c", "-sS", "--etag-save", "nodir/x", Base + "{a,b}",
            "--next", "-sS", "-w", "2[%{urlnum} %{xfer_id} %{exitcode}]", Base + "c",
            "--next", "-sS", createDirectories ? "--create-dirs" : "--no-create-dirs", "-D", headerFile,
            "-w", "3[%{xfer_id} %{conn_id} %{exitcode}]", Base + "d",
            "--next", "-sS", "-D", "never.txt", "-w", "never", Base + "e");

        Diagnostics.Assert("exit code", 23, exitCode);
        Assert.AreEqual(23, exitCode);
        Assert.AreEqual("/{a,b}2[0 0 0]2[0 -1 23]3[-1 -1 23]", Uri.UnescapeDataString(StandardOutputText));
        Assert.StartsWith(firstLine, StandardErrorText);
        Assert.AreEqual(2, Occurrences(StandardErrorText, "curl: (23) Failed writing received data to disk/application\n"));
        Assert.AreEqual(0, Occurrences(StandardErrorText, "curl: (3) "));
        Assert.IsFalse(files.Written.ContainsKey("never.txt"));
        Assert.AreEqual(1, Occurrences(LibcurlSource(), PerformLine));
    }

    private const string PerformLine = "  result = curl_easy_perform(curl);";

    private static int Occurrences(string text, string part) => text.Split(part).Length - 1;

    private string LibcurlSource() =>
        Encoding.UTF8.GetString(files.Written["lc.c"].ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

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
            runsOnWindows: runsOnWindows,
            outputPaths: files);

        int exitCode = await runner.RunAsync(arguments);

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Bytes("stdout", standardOutput.ToArray());
        Diagnostics.Bytes("stderr", standardError.ToArray());
        return exitCode;
    }
}
