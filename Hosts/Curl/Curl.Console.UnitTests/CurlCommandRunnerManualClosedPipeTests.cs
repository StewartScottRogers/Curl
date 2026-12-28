using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that <c>--manual</c> and the other information output into a pipe that closed early end quietly
/// with exit 0 (BL-5042, STD-642).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerManualClosedPipeTests
{
    private readonly InMemoryFileSystem fileSystem = new();
    private readonly RecordingProtocolHandler file = RecordingProtocolHandler.WritingPath("file");

    [TestMethod]
    public async Task RunAsync_ManualWithAClosedPipe_ExitsZeroWithNoStandardError()
    {
        MemoryStream standardError = new();
        int exitCode = await RunAsync(["--manual"], new ClosedPipeStream(), standardError);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(0, standardError.Length);
    }

    [TestMethod]
    public async Task RunAsync_ManualWithAWorkingOutput_PrintsTheWholeManual()
    {
        MemoryStream standardOutput = new();
        MemoryStream standardError = new();
        int exitCode = await RunAsync(["--manual"], standardOutput, standardError);

        Assert.AreEqual(0, exitCode);
        Assert.IsGreaterThan(0, standardOutput.Length);
        Assert.AreEqual(0, standardError.Length);
    }

    [TestMethod]
    public async Task RunAsync_VersionWithAClosedPipe_ExitsWith0AndPrintsNothing()
    {
        MemoryStream standardError = new();
        // STD-642: curl 8.24.0 exits 0 and says nothing for -V to a closed pipe.
        Assert.AreEqual(0, await RunAsync(["--version"], new ClosedPipeStream(), standardError));
        Assert.AreEqual(0, standardError.Length);
    }

    private Task<int> RunAsync(IReadOnlyList<string> arguments, Stream standardOutput, Stream standardError) =>
        new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([file])),
                fileSystem,
                fileSystem,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                terminalColumns: TerminalColumns.Default)
            .RunAsync(arguments);

    private sealed class ClosedPipeStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("The pipe has been ended.");
    }
}

