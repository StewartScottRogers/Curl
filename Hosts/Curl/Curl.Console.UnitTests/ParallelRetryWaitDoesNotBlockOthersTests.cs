using System.Text;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins that under <c>-Z</c> the wait <c>--retry</c> makes between attempts holds back no other transfer to the same
/// host (STD-295, BL-6401). Measured 2026-12-05: with curl 8.23.0, <c>-Z --retry 1 --retry-delay 2</c> over a failing
/// transfer, a 1 second one and a fast one against one server prints <c>200-0 200-0 503-1</c> in about 2.1 seconds, the
/// other two being performed while the failing one waits.
/// </summary>
[TestClass]
public sealed class ParallelRetryWaitDoesNotBlockOthersTests
{
    private readonly ManualTimerTimeProvider clock = new();

    private readonly MemoryStream standardOutput = new();

    private readonly MemoryStream standardError = new();

    private readonly List<string> performed = [];

    private readonly TaskCompletionSource secondStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private string StandardOutputText => Encoding.UTF8.GetString(standardOutput.ToArray());

    [TestMethod]
    public async Task RunAsync_FirstTransferWaitsToRetry_StartsAndEndsTheOthersDuringTheWait()
    {
        int firstAttempts = 0;
        RecordingProtocolHandler http = new("http", context =>
        {
            string path = context.Url.AbsolutePath;
            performed.Add(path);
            if (path == "/b")
            {
                _ = secondStarted.TrySetResult();
            }

            bool failsOnce = path == "/a" && ++firstAttempts == 1;
            return ValueTask.FromResult(failsOnce ? TransferResult.Failure(CurlExitCode.OperationTimedOut, "timed out") : TransferResult.Success(0));
        });

        Task<int> run = RunAsync(http, "-Z", "-s", "--retry", "1", "--retry-delay", "2", "-w", "%{urlnum} ", "http://127.0.0.1:1/a", "http://127.0.0.1:1/b", "http://127.0.0.1:1/c");
        Task winner = await Task.WhenAny(secondStarted.Task, Task.Delay(TimeSpan.FromSeconds(10)));
        bool startedDuringTheWait = ReferenceEquals(winner, secondStarted.Task);
        clock.Advance(2000);
        int exitCode = await run;

        Assert.IsTrue(startedDuringTheWait, "the second transfer must start while the first waits to retry");
        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "/a", "/b", "/c", "/a" }, performed);
        Assert.AreEqual("1 2 0 ", StandardOutputText);
    }

    private Task<int> RunAsync(IProtocolHandler handler, params string[] arguments) =>
        new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([handler])),
                new InMemoryFileSystem(),
                new InMemoryFileSystem(),
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: clock)
            .RunAsync(arguments);
}
