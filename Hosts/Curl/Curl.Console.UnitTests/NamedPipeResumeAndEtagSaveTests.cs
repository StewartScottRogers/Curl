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
/// <c>stat</c> without opening it and transfers the whole resource, and <c>--etag-save &lt;fifo&gt;</c>, as for
/// <c>/dev/null</c>, ends with <c>curl: (23) client returned ERROR on write of 16 bytes</c>, because the
/// file curl truncates before it writes the ETag cannot be truncated. Opening a named pipe for reading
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
    public async Task RunAsync_EtagSaveToANamedPipe_EndsWithWriteErrorBeforeTruncatingIt()
    {
        files.NonRegularPaths.Add("pipe");
        files.ExistingPaths.Add("pipe");

        int exitCode = await RunAsync(AnsweringWithAnEtag(), ["-sS", "--etag-save", "pipe", "-o", "/dev/null", HttpUrl]);

        string standardErrorText = Encoding.UTF8.GetString(standardError.ToArray());
        Diagnostics.Assert("stderr", "curl: (23) client returned ERROR on write of 16 bytes" + Environment.NewLine, standardErrorText);
        Assert.AreEqual("curl: (23) client returned ERROR on write of 16 bytes" + Environment.NewLine, standardErrorText);
        Diagnostics.Assert("exit code", 23, exitCode);
        Diagnostics.Assert("write modes", nameof(FileWriteMode.Append), string.Join(",", files.WriteModes.Distinct()));
        Assert.AreEqual(23, exitCode);
        CollectionAssert.DoesNotContain(files.WriteModes, FileWriteMode.Truncate);
    }

    [TestMethod]
    public async Task WriteAsync_SaveFailsWithAnIoException_TellsTheFailureCallbackTheHeaderLineLengthAndRethrows()
    {
        int? reported = null;
        using EtagSaveStream stream = new((_, _) => throw new IOException("cannot truncate"), null, length => reported = length);

        await Assert.ThrowsExactlyAsync<IOException>(
            async () => await stream.WriteAsync("HTTP/1.1 200 OK\r\nETag: \"abc123\"\r\n\r\n"u8.ToArray()));

        Diagnostics.Assert("reported length", 16, reported);
        Assert.AreEqual(16, reported);
    }

    [TestMethod]
    public async Task WriteAsync_SaveFailsWithAnIoExceptionAndNobodyListening_Rethrows()
    {
        using EtagSaveStream stream = new((_, _) => throw new IOException("cannot truncate"), null);

        await Assert.ThrowsExactlyAsync<IOException>(
            async () => await stream.WriteAsync("HTTP/1.1 200 OK\r\nETag: \"abc123\"\r\n\r\n"u8.ToArray()));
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

    private async Task<int> RunAsync(IProtocolHandler handler, IReadOnlyList<string> arguments)
    {
        Diagnostics.Arrange("command line", string.Join(" ", arguments));
        CurlCommandRunner runner = new(
            _ => new TransferDispatch(new ProtocolDispatcher([handler])),
            files,
            files,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: false,
            outputPaths: files);

        return await runner.RunAsync(arguments);
    }
}
