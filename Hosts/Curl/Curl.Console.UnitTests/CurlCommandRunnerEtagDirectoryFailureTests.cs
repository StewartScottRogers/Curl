using System.Text;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that a <c>--create-dirs</c> directory of an <c>--etag-save</c> file that cannot be made ends the run with exit 23
/// and only curl's line for the directory: no failure line and no <c>-w</c> text for that transfer, as measured with
/// curl 8.24.0 on Windows and Linux (BL-7542).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerEtagDirectoryFailureTests
{
    private const string CannotCreate = "curl: Error creating directory f/x\n";

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new();

    private readonly RecordingProtocolHandler http = new("http", _ => ValueTask.FromResult(TransferResult.Success(0)));

    public CurlCommandRunnerEtagDirectoryFailureTests() => files.DirectoryErrorNumbers["f/x"] = 5;

    [TestMethod]
    [DataRow("-sS")]
    [DataRow("-Z")]
    public async Task RunAsync_FirstTransfersEtagDirectoryCannotBeMade_ReportsOnlyTheDirectoryAndStopsTheRun(string option)
    {
        int exitCode = await RunAsync(
            [option, "-sS", "-w", "%{exitcode}\n", "--create-dirs", "--etag-save", "f/x/h", "http://h.test/a", "--next", "-sS", "-w", "%{exitcode}\n", "http://h.test/b"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotCreate, TextOf(standardError));
        Assert.AreEqual(string.Empty, TextOf(standardOutput));
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_EarlierTransferSkippedForItsEtagFile_DoesNotSayThatNoTransferWasPerformed()
    {
        files.UnwritablePaths.Add("nodir/h");

        int exitCode = await RunAsync(
            ["-sS", "--etag-save", "nodir/h", "http://h.test/a", "--next", "-sS", "--create-dirs", "--etag-save", "f/x/h", "http://h.test/b"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotCreate, TextOf(standardError));
    }

    [TestMethod]
    public async Task RunAsync_LaterTransferOfAParallelBatch_AbandonsTheEarlierOnesWithExit23()
    {
        int exitCode = await RunAsync(
            ["-Z", "-sS", "-w", "%{exitcode} %{url}\n", "http://h.test/a", "--next", "-sS", "-w", "%{exitcode} %{url}\n", "--create-dirs", "--etag-save", "f/x/h", "http://h.test/b"]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotCreate + "curl: (23) Failed writing received data to disk/application\n", TextOf(standardError));
        Assert.AreEqual("23 http://h.test/a\n", TextOf(standardOutput));
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_TransferPastTheFirstParallelBatch_StartsNothingMore()
    {
        int exitCode = await RunAsync(
            [
                "-Z", "--parallel-max", "1", "-sS", "http://h.test/a", "http://h.test/b", "http://h.test/c",
                "--next", "-sS", "-w", "%{exitcode}\n", "--create-dirs", "--etag-save", "f/x/h", "http://h.test/d",
                "--next", "-sS", "http://h.test/e",
            ]);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(CannotCreate, TextOf(standardError));
        Assert.AreEqual(string.Empty, TextOf(standardOutput));
        CollectionAssert.AreEqual(new[] { "/a", "/b", "/c" }, http.Contexts.Select(context => context.Url.AbsolutePath).ToArray());
    }

    private static string TextOf(MemoryStream stream) => Encoding.UTF8.GetString(stream.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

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
