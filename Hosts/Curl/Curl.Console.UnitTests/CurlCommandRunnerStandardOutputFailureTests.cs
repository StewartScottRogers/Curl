using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Original.Protocol.File;
using Curl.Original.Protocol.Telnet;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins, end to end through the real <c>file</c> and <c>telnet</c> handlers, the line and
/// exit code a transfer to a closed standard output ends with, against curl 8.21.0 measured
/// on Windows on 2026-09-26 with <c>curl -sS URL &gt;&amp;-</c> (BL-099): <c>passed N</c> is
/// the write that overflowed curl's 4096-byte stdio buffer and <c>returned M</c> the room
/// that buffer had left for it.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerStandardOutputFailureTests
{
    private static readonly string NewLine = Environment.NewLine;

    private readonly FailingWriteStream closedStandardOutput = new();
    private readonly MemoryStream standardError = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray());

    [TestMethod]
    public async Task RunAsync_FileBodySmallerThanTheStdioBuffer_PrintsFailedWritingBody()
    {
        int exitCode = await RunFileAsync(4095);

        Diagnostics.Assert("exit code", 23, exitCode);
        Assert.AreEqual(23, exitCode);
        Diagnostics.Diff("stderr", "curl: Failed writing body\n", Lf(StandardErrorText));
        Assert.AreEqual("curl: Failed writing body" + NewLine, StandardErrorText);
    }

    [TestMethod]
    [DataRow(4096, "passed 4096 returned 0")]
    [DataRow(4097, "passed 4097 returned 0")]
    [DataRow(8192, "passed 8192 returned 0")]
    [DataRow(16384, "passed 16384 returned 0")]
    [DataRow(16385, "passed 16384 returned 0")]
    [DataRow(20000, "passed 16384 returned 0")]
    public async Task RunAsync_FileBodyFillingTheStdioBuffer_PrintsCurlsPassedReturnedLine(int bodyLength, string counts)
    {
        int exitCode = await RunFileAsync(bodyLength);

        Diagnostics.Assert("exit code", 23, exitCode);
        Assert.AreEqual(23, exitCode);
        Diagnostics.Diff("stderr", "curl: (23) Failure writing output to destination, " + counts + "\n", Lf(StandardErrorText));
        Assert.AreEqual("curl: (23) Failure writing output to destination, " + counts + NewLine, StandardErrorText);
    }

    [TestMethod]
    [DataRow(100, 100, "passed 100 returned 96")]
    [DataRow(300, 100, "passed 300 returned 196")]
    [DataRow(1000, 20, "passed 1000 returned 96")]
    [DataRow(30, 400, "passed 30 returned 16")]
    [DataRow(5000, 5, "passed 4096 returned 0")]
    public async Task RunAsync_TelnetLinesToAClosedStandardOutput_PrintsCurlsPassedReturnedLine(
        int lineLength,
        int lineCount,
        string counts)
    {
        int exitCode = await RunTelnetAsync(lineLength, lineCount);

        Diagnostics.Assert("exit code", 23, exitCode);
        Assert.AreEqual(23, exitCode);
        Diagnostics.Diff("stderr", "curl: (23) Failure writing output to destination, " + counts + "\n", Lf(StandardErrorText));
        Assert.AreEqual("curl: (23) Failure writing output to destination, " + counts + NewLine, StandardErrorText);
    }

    [TestMethod]
    [DataRow("-V")]
    [DataRow("--help")]
    [DataRow("--help all")]
    [DataRow("--help -o")]
    [DataRow("--manual")]
    [DataRow("--ai-help")]
    [DataRow("--ai-help extensions")]
    [DataRow("--ai-help nothing")]
    public async Task RunAsync_InformationToAClosedStandardOutput_ExitsWith0AndPrintsNothing(string arguments)
    {
        // STD-642: curl 8.24.0 exits 0 and says nothing for -V and --help to /dev/full.
        int exitCode = await RunAsync(arguments.Split(' '));

        Diagnostics.Assert("exit code", 0, exitCode);
        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_LibcurlSourceToAClosedStandardOutput_ExitsWith0()
    {
        FileProtocolHandler file = new(new InMemoryFileSystem { ReadContent = [1] });

        int exitCode = await RunAsync(["-sS", "-o", "out", "--libcurl", "-", "file:///body"], file);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(string.Empty, StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_StandardErrorOnAClosedStandardOutput_ExitsWithTheTransfersCode()
    {
        FileProtocolHandler file = new(new InMemoryFileSystem { ReadContent = [1] });

        int exitCode = await RunAsync(["--stderr", "-", "-v", "-o", "out", "file:///body"], file);

        Assert.AreEqual(0, exitCode);
    }

    [TestMethod]
    public async Task RunAsync_UnbufferedBodyToAClosedStandardOutput_PrintsTheClientWriteLine()
    {
        // STD-642: curl 8.24.0 -sS -N to /dev/full printed this for a 6-byte body.
        FileProtocolHandler file = new(new InMemoryFileSystem { ReadContent = new byte[6] });

        int exitCode = await RunAsync(["-sS", "-N", "-w", "%{stderr}%{errormsg}", "file:///body"], file);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(
            "curl: (23) client returned ERROR on write of 6 bytes" + NewLine + "client returned ERROR on write of 6 bytes",
            StandardErrorText);
    }

    [TestMethod]
    public async Task RunAsync_WriteOutErrorMessageAfterABufferedWriteFailure_IsLibcurlsTextForExit23()
    {
        FileProtocolHandler file = new(new InMemoryFileSystem { ReadContent = new byte[6] });

        int exitCode = await RunAsync(["-sS", "-w", "%{stderr}%{errormsg}", "file:///body"], file);

        Assert.AreEqual(23, exitCode);
        Assert.AreEqual(
            "curl: Failed writing body" + NewLine + "Failed writing received data to disk/application",
            StandardErrorText);
    }

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private Task<int> RunFileAsync(int bodyLength)
    {
        FileProtocolHandler file = new(new InMemoryFileSystem { ReadContent = new byte[bodyLength] });
        Diagnostics.Arrange("file body length", bodyLength);

        return RunAsync(["-sS", "file:///body.bin"], file);
    }

    private Task<int> RunTelnetAsync(int lineLength, int lineCount)
    {
        byte[] line = [.. Enumerable.Repeat((byte)'a', lineLength - 2), (byte)'\r', (byte)'\n'];
        ScriptedConnector server = new(Enumerable.Repeat(line, lineCount));
        Diagnostics.Arrange("telnet line length", lineLength);
        Diagnostics.Arrange("telnet line count", lineCount);
        Diagnostics.Bytes("scripted telnet line", line);

        return RunAsync(["-sS", "telnet://127.0.0.1:2323/"], new TelnetProtocolHandler(server));
    }

    private async Task<int> RunAsync(IReadOnlyList<string> arguments, params IProtocolHandler[] handlers)
    {
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));
        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher(handlers)),
                new InMemoryFileSystem(),
                new InMemoryFileSystem(),
                closedStandardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false)
                .RunAsync(arguments);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("stderr", Lf(StandardErrorText));
        return exitCode;
    }
}
