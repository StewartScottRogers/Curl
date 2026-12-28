using System.Text;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that under <c>-Z</c> a <c>--create-dirs</c> output directory that cannot be made in any transfer of the first
/// batch abandons the batch, as curl 8.22.0 does (measured 2026-11-29, BL-6158): nothing starts, every transfer set
/// up so far is reported with exit 23, and nothing after the failing one is set up.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelOutputDirectoryFailureTests
{
    private const string CannotCreate = "curl: Error creating directory f/x\n";

    private const string WriteFailed = "curl: (23) Failed writing received data to disk/application\n";

    private const string WriteOut =
        "%{xfer_id} %{conn_id} %{exitcode} [%{url}] [%{url_effective}] [%{filename_effective}] [%{scheme}] [%{referer}] %{urlnum}\n";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new();

    private readonly RecordingProtocolHandler http = new("http", _ => ValueTask.FromResult(TransferResult.Success(0)));

    private string StandardOutputText => Encoding.UTF8.GetString(standardOutput.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    public CurlCommandRunnerParallelOutputDirectoryFailureTests() => files.DirectoryErrorNumbers["f/x"] = 5;

    [TestMethod]
    public async Task RunAsync_LaterFirstBatchTransferCannotMakeItsOutputDirectory_AbandonsTheBatchWithExit23()
    {
        int exitCode = await RunAsync(["-Z", "-sS", "http://h.test/ok", "--next", "-sS", "--create-dirs", "-o", "f/x/y", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotCreate + WriteFailed + WriteFailed, StandardErrorText);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_AbandonedBatch_WriteOutNumbersAndNamesNothingForTheFailingTransferAlone()
    {
        await RunAsync(
            [
                "-Z", "-sS", "-w", WriteOut, "-o", "ok.txt", "http://h.test/ok",
                "--next", "-sS", "-w", WriteOut, "-e", "http://r.test/", "--create-dirs", "-o", "f/x/y", "http://h.test/a",
                "--next", "-sS", "-w", WriteOut, "http://h.test/later",
            ]);

        Assert.AreEqual(
            "0 -1 23 [http://h.test/ok] [http://h.test/ok] [ok.txt] [] [] 0\n"
            + "-1 -1 23 [http://h.test/a] [] [] [] [] 1\n",
            StandardOutputText);
    }

    [TestMethod]
    [DataRow("http://h.test/a")]
    [DataRow("http://u@h.test/a", DisplayName = "a user name refused only later")]
    public async Task RunAsync_RemoteNameUnderAnOutputDirectoryThatCannotBeMade_AbandonsTheBatch(string url)
    {
        int exitCode = await RunAsync(["-Z", "-sS", "--disallow-username-in-url", "--create-dirs", "--output-dir", "f/x", "-O", url]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotCreate + WriteFailed, StandardErrorText);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_ExtraTransferCannotMakeItsOutputDirectory_StartsNoneOfTheOthers()
    {
        int exitCode = await RunAsync(
            ["-Z", "--parallel-max", "1", "-sS", "http://h.test/ok", "--next", "-sS", "--create-dirs", "-o", "f/x/y", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotCreate + WriteFailed + WriteFailed, StandardErrorText);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_SilentRun_WritesNothingAndExits23()
    {
        int exitCode = await RunAsync(["-Z", "-s", "--create-dirs", "-o", "f/x/y", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_HeaderFileAndOutputDirectoryBothFail_ReportsTheHeaderFile()
    {
        files.UnwritablePaths.Add("nodir/h");

        await RunAsync(["-Z", "-sS", "-D", "nodir/h", "--create-dirs", "-o", "f/x/y", "http://h.test/a"]);

        Assert.AreEqual("curl: Failed to open nodir/h\n" + WriteFailed, StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_OutputDirectoryAndUploadFileBothFail_ReportsTheDirectory()
    {
        await RunAsync(["-Z", "-sS", "--create-dirs", "-o", "f/x/y", "-T", "nofile", "http://h.test/a"]);

        Assert.AreEqual(CannotCreate + WriteFailed, StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_AbandonedBatch_WritesNoCookieJarAndNoSourceForTheFailingTransfer()
    {
        await RunAsync(
            [
                "-Z", "--libcurl", "lc.c", "-sS", "http://h.test/ok",
                "--next", "-sS", "-c", "jar", "--create-dirs", "-o", "f/x/y", "http://h.test/failing",
            ]);

        string source = Encoding.UTF8.GetString(files.Written["lc.c"].ToArray());
        Assert.Contains("http://h.test/ok", source, StringComparison.Ordinal);
        Assert.DoesNotContain("http://h.test/failing", source, StringComparison.Ordinal);
        Assert.IsFalse(files.Written.ContainsKey("jar"));
    }

    [TestMethod]
    [DataRow("-o", "good/y", "http://h.test/a")]
    [DataRow("-o", "-", "http://h.test/a")]
    [DataRow("--no-progress-meter", "-O", "http://h.test/name")]
    public async Task RunAsync_OutputDirectoriesThatCanBeMade_PerformsTheTransfer(string first, string second, string url)
    {
        int exitCode = await RunAsync(["-Z", "-sS", "--create-dirs", first, second, url]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
        Assert.HasCount(1, http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_RemoteNameOfAUrlThatCannotBeParsed_FailsAsTheUrlDoes()
    {
        int exitCode = await RunAsync(["-Z", "-sS", "--create-dirs", "--output-dir", "f/x", "-O", "http://h.test:999999/a"]);

        Assert.AreEqual(3, exitCode);
        Assert.DoesNotContain(CannotCreate, StandardErrorText, StringComparison.Ordinal);
    }

    private Task<int> RunAsync(string[] arguments) =>
        new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: true,
                outputPaths: files)
            .RunAsync(arguments);
}
