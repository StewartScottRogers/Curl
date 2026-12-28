using System.Text;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that <c>--create-dirs</c> makes an <c>-o</c> file's directories even when the transfer is then refused before it
/// connects, as curl 8.23.0 does (measured 2026-12-05 with System32 curl on Windows, BL-6417): a URL whose port does
/// not parse, a <c>-G</c> query that cannot be set and a malformed <c>--resolve</c> entry each leave <c>d/e</c> behind.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerCreateDirsRefusedUrlTests
{
    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem files = new();

    private readonly RecordingProtocolHandler http = new("http", _ => ValueTask.FromResult(TransferResult.Success(0)));

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    [TestMethod]
    [DataRow(3, "http://127.0.0.1:$Port/x")]
    [DataRow(3, "http://127.0.0.1:99999/x")]
    [DataRow(3, "http://a b/x")]
    public async Task RunAsync_UrlCurlRefuses_CreatesTheDirectoriesAndExitsAsTheUrlDoes(int expectedExit, string url)
    {
        int exitCode = await RunAsync("-s", "--create-dirs", "-o", "d/e/f.txt", url);

        Assert.AreEqual(expectedExit, exitCode);
        CollectionAssert.AreEqual(new[] { "d", "d/e" }, files.CreatedDirectories);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_QueryCannotBeSet_CreatesTheDirectories()
    {
        int exitCode = await RunAsync("-s", "--create-dirs", "-G", "-d", "a=b", "-o", "d/e/f.txt", "http://127.0.0.1:99999/x");

        Assert.AreEqual(3, exitCode);
        CollectionAssert.AreEqual(new[] { "d", "d/e" }, files.CreatedDirectories);
    }

    [TestMethod]
    public async Task RunAsync_MalformedResolveEntry_CreatesTheDirectoriesAndExits49()
    {
        int exitCode = await RunAsync("-s", "--create-dirs", "--resolve", "bad", "-o", "d/e/f.txt", "http://127.0.0.1:1/x");

        Assert.AreEqual(49, exitCode);
        CollectionAssert.AreEqual(new[] { "d", "d/e" }, files.CreatedDirectories);
    }

    [TestMethod]
    public async Task RunAsync_MissingUploadFile_CreatesTheOutputDirectoriesAndExits26()
    {
        files.UnreadablePaths.Add("missing/up.txt");

        int exitCode = await RunAsync("-s", "--create-dirs", "-o", "d/e/f.txt", "-T", "missing/up.txt", "http://127.0.0.1:1/x");

        Assert.AreEqual(26, exitCode);
        CollectionAssert.AreEqual(new[] { "d", "d/e" }, files.CreatedDirectories);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_MissingUploadFileWithoutCreateDirs_CreatesNothing()
    {
        files.UnreadablePaths.Add("missing/up.txt");

        int exitCode = await RunAsync("-s", "-o", "d/e/f.txt", "-T", "missing/up.txt", "http://127.0.0.1:1/x");

        Assert.AreEqual(26, exitCode);
        Assert.IsEmpty(files.CreatedDirectories);
    }

    [TestMethod]
    public async Task RunAsync_MissingUploadFileAndDirectoryCannotBeMade_ExitsWithTheDirectoryFailure()
    {
        files.DirectoryErrorNumbers["d"] = 5;

        int exitCode = await RunAsync("-sS", "--create-dirs", "-o", "d/e/f.txt", "-T", "missing/up.txt", "http://127.0.0.1:1/x");

        Assert.AreEqual(23, exitCode);
    }

    [TestMethod]
    public async Task RunAsync_RefusedUrlWithoutCreateDirs_CreatesNothing()
    {
        int exitCode = await RunAsync("-s", "-o", "d/e/f.txt", "http://127.0.0.1:99999/x");

        Assert.AreEqual(3, exitCode);
        Assert.IsEmpty(files.CreatedDirectories);
    }

    [TestMethod]
    public async Task RunAsync_RefusedUrlWithoutOutputFile_CreatesNothing()
    {
        int exitCode = await RunAsync("-s", "--create-dirs", "http://127.0.0.1:99999/x");

        Assert.AreEqual(3, exitCode);
        Assert.IsEmpty(files.CreatedDirectories);
    }

    [TestMethod]
    public async Task RunAsync_RefusedUrlUnderOutputDir_CreatesTheDirectoriesUnderIt()
    {
        int exitCode = await RunAsync("-s", "--create-dirs", "--output-dir", "o", "-o", "d/f.txt", "http://127.0.0.1:99999/x");

        Assert.AreEqual(3, exitCode);
        CollectionAssert.AreEqual(new[] { "o", "o/d" }, files.CreatedDirectories);
    }

    [TestMethod]
    public async Task RunAsync_RefusedUrlAndDirectoryCannotBeMade_ExitsWithTheDirectoryFailure()
    {
        files.DirectoryErrorNumbers["d"] = 5;

        int exitCode = await RunAsync("-sS", "--create-dirs", "-o", "d/e/f.txt", "http://127.0.0.1:99999/x");

        Assert.AreEqual(23, exitCode);
        Assert.Contains("Error creating directory d", StandardErrorText, StringComparison.Ordinal);
    }

    [TestMethod]
    [DataRow("-o", "d/e/f.txt", "http://127.0.0.1:1/x", DisplayName = "a URL that is transferred")]
    [DataRow("-o", "d/e/f.txt", "http://", DisplayName = "a refused URL")]
    [DataRow("--output-dir", "d/e", "http://127.0.0.1:1/x", DisplayName = "a remote name")]
    public async Task RunAsync_DirectoryCannotBeMade_WriteOutKnowsNoFileOrTransfer(string option, string value, string url)
    {
        files.DirectoryErrorNumbers["d"] = 5;

        int exitCode = await RunAsync(
            "-s", "-e", "http://r.test/", "--create-dirs", "--remote-name-all", option, value, "-w",
            "%{filename_effective}|%{url}|%{url_effective}|%{scheme}|%{referer}|%{conn_id}|%{xfer_id}|%{exitcode}", url);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual($"|{url}||||-1|-1|23", Encoding.UTF8.GetString(standardOutput.ToArray()));
    }

    private Task<int> RunAsync(params string[] arguments) =>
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
