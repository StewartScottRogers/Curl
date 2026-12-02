using System.Collections.Concurrent;
using System.Net;
using System.Text;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that a transfer still connecting when a <c>-Z --fail-early</c> failure comes is aborted as it connects,
/// without waiting for the abort delay, so it sends no request (BL-6182, ADR-1525). Measured on curl 8.22.0
/// (Schannel): <c>-Z -sS --etag-save nodir/x 'U/{a,a2}' --next -sS --fail-early U/b --next -sS U/d</c> sends no
/// request, and reports <c>U/b</c>'s transfer with exit 42 after the transfers with no URL.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelFailEarlyAbortBeforeConnectTests
{
    private const string Template = "n=%{urlnum} e=%{exitcode}\\n";

    private static readonly ConnectionOpenedEvent Opened = new()
    {
        HostName = "b",
        RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 80),
        LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 50000),
        ConnectionNumber = 1,
    };

    private readonly TextWaitingStream standardOutput = new();

    private readonly ManualTimerTimeProvider clock = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_TransferConnectingWhenAnotherFails_IsAbortedAndReportedAsItConnects()
    {
        ConnectingHandler http = new();
        string[] arguments = ["-Z", "--fail-early", "-s", "-w", Template, "http://a/1", "http://b/2", "http://c/3"];
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));
        InMemoryFileSystem fileSystem = new();
        Task<int> run = new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                fileSystem,
                fileSystem,
                standardOutput,
                new MemoryStream(),
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: clock)
            .RunAsync(arguments)
            .WaitAsync(TimeSpan.FromSeconds(30));
        await http.WhenStartedAsync("/1");
        await http.WhenStartedAsync("/2");
        await http.WhenStartedAsync("/3");

        http.Of("/1").Ending.SetResult(TransferResult.Failure(CurlExitCode.CouldntConnect, "refused"));
        await standardOutput.WhenEndsWithAsync("n=0 e=7\n");
        http.Of("/2").Events!.ReportConnectionOpened(Opened);
        bool isConnectedOneCancelled = http.Of("/2").Token.IsCancellationRequested;
        await standardOutput.WhenEndsWithAsync("n=1 e=42\n");
        bool isWaitingOneCancelled = http.Of("/3").Token.IsCancellationRequested;
        clock.Advance(1000);
        int exitCode = await run;

        const string Expected = "n=0 e=7\nn=1 e=42\nn=2 e=42\n";
        Diagnostics.Assert("connecting transfer cancelled as it connects", true, isConnectedOneCancelled);
        Diagnostics.Assert("connected transfer cancelled before the delay", false, isWaitingOneCancelled);
        Diagnostics.Diff("stdout", Expected, standardOutput.Text);
        Assert.IsTrue(isConnectedOneCancelled);
        Assert.IsFalse(isWaitingOneCancelled);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual(Expected, standardOutput.Text);
    }

    [TestMethod]
    public async Task RunAsync_TransferConnectedAfterAnotherFails_PrintsOneConnect()
    {
        ConnectingHandler http = new();
        string[] arguments = ["-Z", "--fail-early", "-s", "-w", "c=%{num_connects} e=%{exitcode}\n", "http://a/1", "http://b/2", "http://c/3"];
        InMemoryFileSystem fileSystem = new();
        Task<int> run = new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                fileSystem,
                fileSystem,
                standardOutput,
                new MemoryStream(),
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: clock)
            .RunAsync(arguments)
            .WaitAsync(TimeSpan.FromSeconds(30));
        await http.WhenStartedAsync("/1");
        await http.WhenStartedAsync("/2");
        await http.WhenStartedAsync("/3");

        http.Of("/1").Ending.SetResult(TransferResult.Failure(CurlExitCode.CouldntConnect, "refused"));
        await standardOutput.WhenEndsWithAsync("c=0 e=7\n");
        http.Of("/2").Events!.ReportConnectionOpened(Opened);
        await standardOutput.WhenEndsWithAsync("c=1 e=42\n");
        clock.Advance(1000);
        await run;

        Assert.AreEqual("c=0 e=7\nc=1 e=42\nc=0 e=42\n", standardOutput.Text);
    }

    // curl on Windows keeps standard output in text mode under -B, and otherwise sets it to binary as it sets the
    // first transfer up, so even the -w lines written before that transfer is performed end in a bare line feed.
    [TestMethod]
    [DataRow("--no-use-ascii", false, "\n")]
    [DataRow("--no-use-ascii", true, "\n")]
    [DataRow("--use-ascii", true, "\r\n")]
    public async Task RunAsync_FirstBatchTransferWithNoUrlFailsUnderFailEarly_ConnectingOneSendsNoRequest(
        string asciiOption,
        bool runsOnWindows,
        string lineEnding)
    {
        ConnectingAtOnceHandler http = new();
        InMemoryFileSystem fileSystem = new();
        fileSystem.UnwritablePaths.Add("nodir/x");
        MemoryStream output = new();
        MemoryStream error = new();
        string[] arguments =
        [
            "-Z", "-sS", asciiOption, "--etag-save", "nodir/x", "http://a/{a,a2}",
            "--next", "-sS", asciiOption, "--fail-early", "-w", Template, "http://a/b",
            "--next", "-sS", asciiOption, "-w", Template, "http://a/d",
        ];
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                fileSystem,
                fileSystem,
                output,
                error,
                new MemoryStream(),
                runsOnWindows: runsOnWindows,
                timeProvider: clock)
            .RunAsync(arguments)
            .WaitAsync(TimeSpan.FromSeconds(30));

        string expectedOutput = "n=0 e=3\nn=0 e=3\nn=0 e=42\n".Replace("\n", lineEnding, StringComparison.Ordinal);
        const string ExpectedError = "curl: (3) No URL set\ncurl: (3) No URL set\n"
            + "curl: (42) Transfer aborted due to critical error in another transfer\n";
        // Standard error's line endings are the platform's.
        string errorText = Encoding.UTF8.GetString(error.ToArray()).ReplaceLineEndings("\n");
        Diagnostics.Assert("requests sent", 0, http.RequestsSent);
        Diagnostics.Diff("stdout", expectedOutput, Encoding.UTF8.GetString(output.ToArray()));
        Diagnostics.Diff("stderr", ExpectedError, errorText);
        Assert.AreEqual(0, http.RequestsSent);
        Assert.AreEqual(3, exitCode);
        Assert.AreEqual(expectedOutput, Encoding.UTF8.GetString(output.ToArray()));
        Assert.AreEqual(ExpectedError, errorText);
    }

    // The -w line of a transfer with no URL ends in a bare line feed off Windows when no transfer has switched
    // standard output to binary: every other transfer writes to a file (BL-6187).
    [TestMethod]
    public async Task RunAsync_NoUrlTransferOffWindowsWithEveryOtherTransferWritingToFile_EndsItsLineInLineFeed()
    {
        ConnectingAtOnceHandler http = new();
        InMemoryFileSystem fileSystem = new();
        fileSystem.UnwritablePaths.Add("nodir/x");
        MemoryStream output = new();
        string[] arguments = ["-Z", "-sS", "-o", "out", "-w", Template, "--etag-save", "nodir/x", "http://a/{a,a2}", "--next", "-sS", "-o", "out2", "-w", Template, "http://a/d"];

        await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                fileSystem,
                fileSystem,
                output,
                new MemoryStream(),
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: clock)
            .RunAsync(arguments)
            .WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual("n=0 e=0\nn=0 e=3\n", Encoding.UTF8.GetString(output.ToArray()));
    }

    // Measured on curl 8.22.0: -Z -sS --fail-early U/a 'http://127.0.0.1:99999/' sends no request, writes
    // "1 3" then "0 42" for -w '%{urlnum} %{exitcode}\n' and exits 3 (BL-6187).
    [TestMethod]
    public async Task RunAsync_LaterFirstBatchTransferFailsAtOnceWithUrlError_SendsNoRequest()
    {
        ConnectingAtOnceHandler http = new();
        InMemoryFileSystem fileSystem = new();
        MemoryStream output = new();
        MemoryStream error = new();
        string[] arguments = ["-Z", "-sS", "--fail-early", "-w", "u=%{urlnum} e=%{exitcode}\n", "http://a/a", "http://a:99999/"];

        int exitCode = await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([http])),
                fileSystem,
                fileSystem,
                output,
                error,
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: clock)
            .RunAsync(arguments)
            .WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(0, http.RequestsSent);
        Assert.AreEqual(3, exitCode);
        Assert.AreEqual("u=1 e=3\nu=0 e=42\n", Encoding.UTF8.GetString(output.ToArray()));
    }

    /// <summary>Connects at once, as a loopback connect can, and sends its request unless it was aborted by then.</summary>
    private sealed class ConnectingAtOnceHandler : IProtocolHandler
    {
        private int requestsSent;

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public int RequestsSent => requestsSent;

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            context.Events.ReportInfo("  Trying 127.0.0.1:80...");
            context.Events.ReportConnectionOpened(Opened);
            context.CancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref requestsSent);
            return ValueTask.FromResult(TransferResult.Success(0));
        }
    }

    /// <summary>One held transfer: what it reports to, its token, and the result the test ends it with.</summary>
    private sealed class HeldTransfer
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<TransferResult> Ending { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ITransferEvents? Events { get; set; }

        public CancellationToken Token { get; set; }
    }

    /// <summary>
    /// Holds each transfer until the test ends it or its token is cancelled; the second is held connecting and
    /// the third connected.
    /// </summary>
    private sealed class ConnectingHandler : IProtocolHandler
    {
        private readonly ConcurrentDictionary<string, HeldTransfer> transfers = new();

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public HeldTransfer Of(string path) => transfers.GetOrAdd(path, _ => new HeldTransfer());

        public Task WhenStartedAsync(string path) => Of(path).Started.Task.WaitAsync(TimeSpan.FromSeconds(30));

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            string path = context.Url.AbsolutePath;
            HeldTransfer transfer = Of(path);
            transfer.Events = context.Events;
            transfer.Token = context.CancellationToken;
            if (path != "/1")
            {
                context.Events.ReportInfo("  Trying 127.0.0.1:80...");
            }

            if (path == "/3")
            {
                context.Events.ReportRequestHeader("GET /3 HTTP/1.1\r\n\r\n"u8);
            }

            transfer.Started.TrySetResult();
            return await transfer.Ending.Task.WaitAsync(context.CancellationToken);
        }
    }
}
