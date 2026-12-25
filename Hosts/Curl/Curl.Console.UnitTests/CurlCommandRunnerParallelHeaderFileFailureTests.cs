using System.Text;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that under <c>-Z</c> a <c>-D</c> file that cannot be opened in any transfer of the first batch abandons
/// the batch, as curl 8.22.0 does (measured 2026-11-29, BL-6145): nothing starts, every transfer set up so far is
/// reported with exit 23, and nothing after the failing one is set up.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelHeaderFileFailureTests
{
    private const string CannotOpen = "curl: Failed to open nodir/h\n";

    private const string WriteFailed = "curl: (23) Failed writing received data to disk/application\n";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new();

    private readonly RecordingProtocolHandler http = new("http", _ => ValueTask.FromResult(TransferResult.Success(0)));

    private string StandardOutputText => Encoding.UTF8.GetString(standardOutput.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    public CurlCommandRunnerParallelHeaderFileFailureTests() => files.UnwritablePaths.Add("nodir/h");

    [TestMethod]
    public async Task RunAsync_LaterFirstBatchTransferCannotOpenItsHeaderFile_AbandonsTheBatchWithExit23()
    {
        int exitCode = await RunAsync(["-Z", "-sS", "http://h.test/ok", "--next", "-sS", "-D", "nodir/h", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotOpen + WriteFailed + WriteFailed, StandardErrorText);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_FirstTransferCannotOpenItsHeaderFile_NeverOpensALaterUploadFile()
    {
        int exitCode = await RunAsync(
            ["-Z", "-sS", "http://h.test/ok", "-D", "nodir/h", "--next", "-sS", "-T", "nofile", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotOpen + WriteFailed, StandardErrorText);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_HeaderFileAndUploadFileBothCannotBeOpened_ReportsTheHeaderFile()
    {
        int exitCode = await RunAsync(["-Z", "-sS", "-D", "nodir/h", "-T", "nofile", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotOpen + WriteFailed, StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_ExtraTransferCannotOpenItsHeaderFile_StartsNoneOfTheOthers()
    {
        int exitCode = await RunAsync(
            ["-Z", "--parallel-max", "1", "-sS", "http://h.test/ok", "--next", "-sS", "-D", "nodir/h", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotOpen + WriteFailed + WriteFailed, StandardErrorText);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_AbandonedBatch_RunsEachSetUpTransfersWriteOutWithExitCode23()
    {
        await RunAsync(
            ["-Z", "-sS", "-w", "[%{urlnum} %{exitcode}]\n", "http://h.test/ok", "--next", "-sS", "-w", "[%{urlnum} %{exitcode}]\n", "-D", "nodir/h", "http://h.test/a"]);

        Assert.AreEqual("[0 23]\n[1 23]\n", StandardOutputText);
    }

    [TestMethod]
    public async Task RunAsync_HeaderFileDirectoryCannotBeCreated_AbandonsTheBatch()
    {
        files.DirectoryErrorNumbers["full"] = 28;

        int exitCode = await RunAsync(
            ["-Z", "-sS", "http://h.test/ok", "--next", "-sS", "--create-dirs", "-D", "full/h", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        Assert.EndsWith(WriteFailed + WriteFailed, StandardErrorText, StringComparison.Ordinal);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    [DataRow("good/h")]
    [DataRow("-")]
    [DataRow("%")]
    public async Task RunAsync_HeaderDestinationThatOpens_PerformsEveryTransfer(string headerFile)
    {
        int exitCode = await RunAsync(["-Z", "-sS", "-D", headerFile, "http://h.test/a", "http://h.test/b"]);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
        Assert.HasCount(2, http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_LaterHeaderFileCannotBeOpened_CreatesTheEarlierOnesAndWritesNoSourceForTheFailingOne()
    {
        await RunAsync(
            ["-Z", "--libcurl", "lc.c", "-sS", "-D", "good/h", "http://h.test/ok", "--next", "-sS", "-D", "nodir/h", "http://h.test/failing"]);

        string source = Encoding.UTF8.GetString(files.Written["lc.c"].ToArray());
        Assert.IsTrue(files.Written.ContainsKey("good/h"));
        Assert.Contains("http://h.test/ok", source, StringComparison.Ordinal);
        Assert.DoesNotContain("http://h.test/failing", source, StringComparison.Ordinal);
    }

    [TestMethod]
    public async Task RunAsync_FirstBatchHeaderFileThatCannotBeSought_OpensItOnceAndWritesTheHeadThere()
    {
        files.UnseekablePaths.Add("pipe");

        int exitCode = await RunAsync(["-Z", "-sS", "-D", "pipe", "http://h.test/a"], WritingHeads());

        Assert.AreEqual(0, exitCode);
        Assert.HasCount(1, files.WriteModes);
        Assert.AreEqual("head of /a\r\n", Encoding.UTF8.GetString(files.Written["pipe"].ToArray()));
        Assert.IsFalse(files.Written["pipe"].CanWrite);
    }

    [TestMethod]
    public async Task RunAsync_BatchAbandonedAfterAnUnseekableHeaderFileOpened_ClosesIt()
    {
        files.UnseekablePaths.Add("pipe");

        int exitCode = await RunAsync(
            ["-Z", "-sS", "-D", "pipe", "http://h.test/ok", "--next", "-sS", "-D", "nodir/h", "http://h.test/a"]);

        Assert.AreEqual(23, exitCode);
        CollectionAssert.AreEqual(
            new[] { FileWriteMode.Truncate, FileWriteMode.Truncate, FileWriteMode.Append },
            files.WriteModes,
            "a -D file that cannot be opened truncated is tried again for appending (BL-7175)");
        Assert.IsFalse(files.Written["pipe"].CanWrite);
    }

    [TestMethod]
    public async Task RunAsync_TwoFirstBatchTransfersSharingARegularHeaderFile_WriteBothHeads()
    {
        InMemoryFileSystem appending = new() { AppendsToWrittenContent = true };

        int exitCode = await RunAsync(
            ["-Z", "--parallel-max", "1", "-sS", "-D", "heads", "http://h.test/a", "http://h.test/b"],
            WritingHeads(),
            appending);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("head of /a\r\nhead of /b\r\n", Encoding.UTF8.GetString(appending.Written["heads"].ToArray()));
    }

    private static RecordingProtocolHandler WritingHeads() =>
        new("http", async context =>
        {
            await context.HeaderOutput!.WriteAsync(
                Encoding.UTF8.GetBytes($"head of {context.Url.AbsolutePath}\r\n"),
                context.CancellationToken);
            return TransferResult.Success(0);
        });

    private Task<int> RunAsync(string[] arguments, RecordingProtocolHandler? handler = null, InMemoryFileSystem? fileSystem = null) =>
        new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([handler ?? http])),
                fileSystem ?? files,
                fileSystem ?? files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: true,
                outputPaths: fileSystem ?? files)
            .RunAsync(arguments);
}
