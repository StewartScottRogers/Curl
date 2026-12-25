using System.Diagnostics;
using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.File;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins <c>-C -</c> and <c>--etag-save</c> on a named pipe (BL-6238, fitness finding STD-278), measured on
/// the OpenSSL curl 8.18.0 for Linux on 2026-12-03: <c>-C - -o &lt;fifo&gt;</c> sizes the pipe as 0 through
/// <c>stat</c> without opening it and transfers the whole resource, and <c>--etag-save &lt;fifo&gt;</c> ended with <c>curl: (23)</c> on 8.18.0, which
/// truncated the file; curl 8.24.0 writes the ETag to a pipe or device after the transfer without truncating it and
/// exits 0 (BL-6810). Opening a named pipe for reading
/// waits for a writer, which for <c>-C -</c> was the transfer itself, so both used to hang.
/// </summary>
[TestClass]
public sealed class NamedPipeResumeAndEtagSaveTests
{
    private const string SourceUrl = "file:///source.txt";

    private const string HttpUrl = "http://127.0.0.1:18638/x";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem files = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_ContinueAtOutputSizeToANamedPipe_SizesItZeroWithoutOpeningItForReading()
    {
        files.NonRegularPaths.Add("pipe");
        files.ExistingContent["pipe"] = Encoding.ASCII.GetBytes("would block, so never read");
        InMemoryFileSystem source = new() { ReadContent = Encoding.ASCII.GetBytes("0123456789") };

        int exitCode = await RunAsync(new FileProtocolHandler(source), ["-C", "-", "-o", "pipe", SourceUrl]);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("opened for reading", string.Empty, string.Join(",", files.ReadPaths));
        Diagnostics.Diff("pipe content", "0123456789", Encoding.ASCII.GetString(files.Written["pipe"].ToArray()));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(0, files.ReadPaths.Count);
        Assert.AreEqual("0123456789", Encoding.ASCII.GetString(files.Written["pipe"].ToArray()));
    }

    [TestMethod]
    public async Task RunAsync_LibcurlContinueAtOutputSizeToANamedPipe_WritesResumeFromZero()
    {
        files.NonRegularPaths.Add("pipe");
        InMemoryFileSystem source = new() { ReadContent = Encoding.ASCII.GetBytes("0123456789") };

        await RunAsync(new FileProtocolHandler(source), ["-s", "--libcurl", "-", "-C", "-", "-o", "pipe", SourceUrl]);

        string generated = Encoding.UTF8.GetString(standardOutput.ToArray());
        Assert.Contains("CURLOPT_URL", generated);
        Assert.DoesNotContain("CURLOPT_RESUME_FROM_LARGE", generated);
    }

    [TestMethod]
    public async Task RunAsync_EtagSaveToANamedPipe_WritesTheEtagWithoutTruncatingItAndExitsZero()
    {
        files.NonRegularPaths.Add("pipe");
        files.ExistingPaths.Add("pipe");

        int exitCode = await RunAsync(AnsweringWithAnEtag(), ["-sS", "--etag-save", "pipe", HttpUrl]);

        string standardErrorText = Encoding.UTF8.GetString(standardError.ToArray());
        Diagnostics.Assert("stderr", string.Empty, standardErrorText);
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("pipe bytes written", "\"abc123\"\n", Encoding.ASCII.GetString(files.Written["pipe"].ToArray()));
        Assert.AreEqual(string.Empty, standardErrorText);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("\"abc123\"\n", Encoding.ASCII.GetString(files.Written["pipe"].ToArray()));
        CollectionAssert.DoesNotContain(files.WriteModes, FileWriteMode.Truncate);
    }

    [TestMethod]
    public async Task RunAsync_EtagSaveToAWindowsNamedPipeName_WritesTheEtagWithoutTruncatingItAndExitsZero()
    {
        const string pipe = @"\\.\pipe\etag";

        int exitCode = await RunAsync(AnsweringWithAnEtag(), ["-sS", "--etag-save", pipe, HttpUrl], runsOnWindows: true);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("pipe bytes written", "\"abc123\"\n", Encoding.ASCII.GetString(files.Written[pipe].ToArray()));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("\"abc123\"\n", Encoding.ASCII.GetString(files.Written[pipe].ToArray()));
        CollectionAssert.DoesNotContain(files.WriteModes, FileWriteMode.Truncate);
    }

    [TestMethod]
    public async Task RunAsync_EtagSaveToANamedPipeWhoseTransferFails_ClosesItWithoutWritingTheEtag()
    {
        files.NonRegularPaths.Add("pipe");
        RecordingProtocolHandler failing = new("http", context => ValueTask.FromResult(TransferResult.Failure(CurlExitCode.CouldntConnect, "refused")));

        int exitCode = await RunAsync(failing, ["-s", "--etag-save", "pipe", HttpUrl]);

        Diagnostics.Assert("exit code", (int)CurlExitCode.CouldntConnect, exitCode);
        Diagnostics.Assert("pipe bytes written", 0, files.Written["pipe"].ToArray().Length);
        Assert.AreEqual((int)CurlExitCode.CouldntConnect, exitCode);
        Assert.AreEqual(0, files.Written["pipe"].ToArray().Length);
    }

    [TestMethod]
    public void IsSpecialFile_RegularFileDirectoryAndMissingPath_IsFalse()
    {
        string root = Directory.CreateTempSubdirectory("curl-bl6238-").FullName;
        try
        {
            string file = Path.Combine(root, "file");
            File.WriteAllText(file, "x");
            PhysicalOutputPaths paths = new(path => File.Exists(path), CRuntimeErrorNumbers.Windows);

            Diagnostics.Assert("file / directory / missing", "False/False/False", $"{paths.IsSpecialFile(file)}/{paths.IsSpecialFile(root)}/{paths.IsSpecialFile(Path.Combine(root, "none"))}");
            Assert.IsFalse(paths.IsSpecialFile(file));
            Assert.IsFalse(paths.IsSpecialFile(root));
            Assert.IsFalse(paths.IsSpecialFile(Path.Combine(root, "none")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void IsSpecialFile_ExistingFileTheRegularFileTestRejects_IsTrue()
    {
        string root = Directory.CreateTempSubdirectory("curl-bl6238-").FullName;
        try
        {
            string file = Path.Combine(root, "special");
            File.WriteAllText(file, "x");
            PhysicalOutputPaths paths = new(_ => false, CRuntimeErrorNumbers.Windows);

            Assert.IsTrue(paths.IsSpecialFile(file));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void IsSpecialFile_WithoutARegularFileTest_IsFalseAsOnWindows()
    {
        string root = Directory.CreateTempSubdirectory("curl-bl6238-").FullName;
        try
        {
            string file = Path.Combine(root, "file");
            File.WriteAllText(file, "x");
            PhysicalOutputPaths paths = new(isRegularFile: null, CRuntimeErrorNumbers.Windows);

            Assert.IsFalse(paths.IsSpecialFile(file));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public async Task IsSpecialFile_ARealNamedPipeAndARealRegularFile_TellsThemApart()
    {
        string root = Directory.CreateTempSubdirectory("curl-bl6238-pipe-").FullName;
        try
        {
            string pipe = Path.Combine(root, "pipe");
            using (Process makePipe = Process.Start("mkfifo", [pipe]))
            {
                await makePipe.WaitForExitAsync(TestContext.CancellationToken);
                Assert.AreEqual(0, makePipe.ExitCode);
            }

            string file = Path.Combine(root, "file");
            File.WriteAllText(file, "x");
            PhysicalOutputPaths paths = new();

            Assert.IsTrue(paths.IsSpecialFile(pipe));
            Assert.IsFalse(paths.IsSpecialFile(file));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static RecordingProtocolHandler AnsweringWithAnEtag() =>
        new("http", async context =>
        {
            try
            {
                await context.HeaderOutput!.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nETag: \"abc123\"\r\n\r\n"u8.ToArray(), context.CancellationToken);
            }
            catch (IOException)
            {
                return TransferResult.Failure(CurlExitCode.WriteError, "Failed writing received data to disk/application");
            }

            await context.Output.WriteAsync("hi"u8.ToArray(), context.CancellationToken);
            return TransferResult.Success(2) with { Report = new TransferReport { ResponseCode = 200 } };
        });

    private async Task<int> RunAsync(IProtocolHandler handler, IReadOnlyList<string> arguments, bool runsOnWindows = false)
    {
        Diagnostics.Arrange("command line", string.Join(" ", arguments));
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher([handler])),
            files,
            files,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: runsOnWindows,
            outputPaths: files);

        return await runner.RunAsync(arguments);
    }
}
