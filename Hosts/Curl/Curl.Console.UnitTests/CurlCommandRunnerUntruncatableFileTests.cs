using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins <c>-D</c> and <c>--etag-save</c> on a file that can be appended to but not opened truncated, as a
/// hidden file on Windows: curl 8.24.0 exits 0, adds the headers after what the <c>-D</c> file holds and
/// replaces what the <c>--etag-save</c> file holds (measured 2026-12-23, BL-7175).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerUntruncatableFileTests
{
    private const string Url = "http://127.0.0.1:18175/e";

    private const string HeaderLines = "HTTP/1.1 200 OK\r\nETag: \"n\"\r\n\r\n";

    private readonly MemoryStream standardOutput = new();
    private readonly MemoryStream standardError = new();
    private readonly InMemoryFileSystem files = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RunAsync_DumpHeaderToAnUntruncatableFile_AppendsTheHeaders(bool parallel)
    {
        files.UntruncatablePaths.Add("h");
        files.ExistingContent["h"] = "old\n"u8.ToArray();
        string[] arguments = parallel ? ["-sS", "-Z", "-D", "h", Url] : ["-sS", "-D", "h", Url];

        int exitCode = await RunAsync(arguments);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("h", "old\n" + HeaderLines, WrittenText("h"));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("old\n" + HeaderLines, WrittenText("h"));
    }

    [TestMethod]
    public async Task RunAsync_EtagSaveToAnUntruncatableFile_ReplacesWhatItHolds()
    {
        files.UntruncatablePaths.Add("h");
        files.ExistingContent["h"] = "old-old-old-old\n"u8.ToArray();

        int exitCode = await RunAsync(["-sS", "--etag-save", "h", Url]);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("h", "\"n\"\n", WrittenText("h"));
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual("\"n\"\n", WrittenText("h"));
    }

    private string WrittenText(string path) => Encoding.ASCII.GetString(files.Written[path].ToArray());

    private async Task<int> RunAsync(IReadOnlyList<string> arguments)
    {
        Diagnostics.Arrange("command line", string.Join(" ", arguments));
        RecordingProtocolHandler http = new("http", async context =>
        {
            if (context.HeaderOutput is { } headerOutput)
            {
                foreach (string line in HeaderLines.Split("\r\n")[..^1])
                {
                    await headerOutput.WriteAsync(Encoding.ASCII.GetBytes(line + "\r\n"), context.CancellationToken);
                }
            }

            return TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 200 } };
        });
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
        Diagnostics.Bytes("stderr", standardError.ToArray());
        return exitCode;
    }
}
