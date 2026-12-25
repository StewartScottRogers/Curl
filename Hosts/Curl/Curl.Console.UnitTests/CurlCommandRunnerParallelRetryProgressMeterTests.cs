using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that a <c>-Z</c> run's combined progress meter counts a file once when <c>--retry</c> resumes it
/// after the bytes an attempt kept, as curl 8.24.0 does (upstream case 3040, <c>tool_progress: count
/// retried transfers once</c>, BL-6797): the last line reads <c>100 --     26</c> and not the last
/// attempt's share of the file.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelRetryProgressMeterTests
{
    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly InMemoryFileSystem fileSystem = new();

    private readonly ManualTimerTimeProvider clock = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private string StandardErrorText => Encoding.UTF8.GetString(standardError.ToArray());

    [TestMethod]
    public async Task RunAsync_ParallelResumedRetriesKeepingBytes_EndsTheMeterWithTheWholeFile()
    {
        Diagnostics.Arrange("attempts", "5 of 26 bytes then a 206 of 6 bytes, both failing, then a 206 of 15 bytes");
        ResumableAttemptsHandler handler = new((5, 26, 200), (6, 6, 206), (15, 15, 206));

        int exitCode = await RunAsync(handler, "-Z", "-C", "-", "--retry", "4", "--retry-all-errors", "-o", "out", "http://a.test/1");

        string lastLine = StandardErrorText.TrimEnd('\r', '\n').Split('\r')[^1];
        Diagnostics.Act("last meter line", lastLine);
        Diagnostics.Assert("exit code", 0, exitCode);
        Assert.AreEqual(0, exitCode);
        StringAssert.StartsWith(lastLine, "100 --     26     0     1     0");
    }

    private async Task<int> RunAsync(ResumableAttemptsHandler handler, params string[] arguments)
    {
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));
        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            Task<int> run = new CurlCommandRunner(
                    _ => new TransferDispatch(new ProtocolDispatcher([handler])),
                    fileSystem,
                    fileSystem,
                    standardOutput,
                    standardError,
                    new MemoryStream(),
                    runsOnWindows: false,
                    writesProgressMeter: true,
                    timeProvider: clock)
                .RunAsync(arguments);
            for (int step = 0; !run.IsCompleted && step < 2000; step++)
            {
                clock.Advance(1000);
                await Task.Delay(5);
            }

            exitCode = await run;
        }

        Diagnostics.Act("stderr", StandardErrorText);
        return exitCode;
    }

    /// <summary>
    /// An <c>http</c> handler whose attempts each write some bytes and report a download of them, as the
    /// scripted answers say; every attempt but the last fails so it is retried.
    /// </summary>
    /// <param name="attempts">Each attempt's bytes written, expected download size and response code.</param>
    private sealed class ResumableAttemptsHandler(params (int Bytes, long Total, int ResponseCode)[] attempts) : IProtocolHandler
    {
        private int attemptsMade;

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            (int bytes, long total, int responseCode) = attempts[attemptsMade++];
            await context.Output.WriteAsync(new byte[bytes]);
            context.Progress.ReportDownloaded(bytes, total);
            TransferReport report = new()
            {
                Method = "GET",
                ResponseCode = responseCode,
                ResponseHeaders = [new KeyValuePair<string, string>("Accept-Ranges", "bytes")],
            };

            return attemptsMade < attempts.Length
                ? TransferResult.Failure(CurlExitCode.CouldntConnect, "Could not connect to server") with { Report = report }
                : TransferResult.Success(bytes) with { Report = report };
        }
    }
}
