using Curl.Core.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>
/// Pins <see cref="MaxTimeWatchdog.FailureOf" /> (BL-7548): <c>-m</c> passing while a connect resolves its host name is
/// curl 8.24.0's <c>Resolving timed out</c>, and anything else is <see cref="MaxTimeWatchdog.Failure" />.
/// </summary>
[TestClass]
public sealed class MaxTimeWatchdogFailureOfTests
{
    [TestMethod]
    [DataRow(true, false, "Resolving timed out after 1000 milliseconds", DisplayName = "resolving")]
    [DataRow(false, false, "Connection timed out after 1000 milliseconds", DisplayName = "connecting")]
    [DataRow(true, true, "Operation timed out after 1000 milliseconds with 0 bytes received", DisplayName = "a later connect of a started transfer")]
    public void FailureOf_CancelledAttempt_NamesWhatWasAwaited(bool arrivedWhileResolving, bool transferStarted, string expected)
    {
        HandFiredTimeProvider clock = new();
        using MaxTimeWatchdog watchdog = new(TimeSpan.FromSeconds(1), clock);
        if (transferStarted)
        {
            watchdog.WatchProgress(new IgnoringProgress()).ReportTransferStarted();
        }

        OperationCanceledException cancelled = new(watchdog.Token);
        cancelled.Data[ConnectCancellationKeys.ArrivedWhileResolving] = arrivedWhileResolving;
        clock.Advance(TimeSpan.FromSeconds(1));
        clock.Fire();

        TransferResult failure = watchdog.FailureOf(cancelled);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, failure.ExitCode);
        Assert.AreEqual(expected, failure.ErrorMessage);
    }

    [TestMethod]
    public void FailureOf_Null_Throws()
    {
        using MaxTimeWatchdog watchdog = new(TimeSpan.FromSeconds(1), new HandFiredTimeProvider());

        Assert.ThrowsExactly<ArgumentNullException>(() => watchdog.FailureOf(null!));
    }

    private sealed class IgnoringProgress : ITransferProgress
    {
        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal)
        {
        }

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }
    }
}
