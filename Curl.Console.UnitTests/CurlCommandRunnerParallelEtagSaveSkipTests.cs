using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins how a <c>-Z</c> run skips a transfer of its first batch whose <c>--etag-save</c> file cannot be created: its
/// <c>-T</c> or <c>-F</c> file is not opened, nothing of it is reported or written to <c>--libcurl</c>, and a run of
/// nothing but skipped transfers exits 0 without <c>no transfer performed</c> (curl 8.22.0, measured 2026-11-29 on
/// Windows, BL-6156 Notes).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelEtagSaveSkipTests
{
    private const string Base = "http://127.0.0.1:18656/";

    private const string SkipWarning = "Warning: Failed creating file for saving etags: \"nodir/x\". Skip this transfer\n";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem files = new();
    private readonly RecordingProtocolHandler http = RecordingProtocolHandler.WritingPath("http");

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);

    [TestMethod]
    [DataRow("-T", "nofile", DisplayName = "-T")]
    [DataRow("-F", "f=@nofile", DisplayName = "-F")]
    public async Task RunAsync_ParallelSkippedFirstBatchTransferWithAMissingFile_OpensNothingAndExits0(string option, string value)
    {
        int exitCode = await RunAsync(
            "-Z", "--libcurl", "lc.c", "-w", "[%{exitcode}]", "--etag-compare", "noetag", "--etag-save", "nodir/x", option, value, Base + "a");

        string expected = "Warning: Failed to open noetag: No such file or directory\n" + SkipWarning;
        string source = Encoding.UTF8.GetString(files.Written["lc.c"].ToArray());
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("stderr", expected, StandardErrorText);
        Diagnostics.Assert("--libcurl source", "no transfer", source);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(expected, StandardErrorText);
        Assert.IsEmpty(standardOutput.ToArray());
        Assert.IsEmpty(http.Contexts);
        Assert.DoesNotContain("nofile", files.ReadPaths);
        Assert.DoesNotContain(Base, source);
        Assert.DoesNotContain("nofile", source);
    }

    [TestMethod]
    public async Task RunAsync_ParallelEveryGroupSkipped_ExitsWith0AndNoLineOfItsOwn()
    {
        int exitCode = await RunAsync(
            "-Z", "--etag-save", "nodir/x", Base + "a",
            "--next", "--etag-save", "nodir/x", Base + "b");

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("stderr", SkipWarning + SkipWarning, StandardErrorText);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(SkipWarning + SkipWarning, StandardErrorText);
        Assert.IsEmpty(http.Contexts);
    }

    [TestMethod]
    public async Task RunAsync_ParallelSkippedTransferBeforeAGroupWithAMissingUpload_PerformsTheSkippedUrlWithoutIt()
    {
        int exitCode = await RunAsync(
            "-Z", "-s", "--libcurl", "lc.c", "--etag-save", "nodir/x", Base + "a",
            "--next", "-s", "-T", "nofile", Base + "b");

        string source = Encoding.UTF8.GetString(files.Written["lc.c"].ToArray());
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("stderr", string.Empty, StandardErrorText);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
        Assert.AreEqual("/a", string.Join(",", http.Contexts.Select(context => context.Url.AbsolutePath)));
        Assert.IsNull(http.Contexts[0].Upload);
        Assert.DoesNotContain("nofile", files.ReadPaths);
        Assert.DoesNotContain("nofile", source);
    }

    private async Task<int> RunAsync(params string[] arguments)
    {
        files.UnwritablePaths.Add("nodir/x");
        files.UnreadablePaths.UnionWith(["noetag", "nofile"]);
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
