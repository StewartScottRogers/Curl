using Curl.Core.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>
/// STD-266 (BL-6226): <c>-m</c> passing while a <c>--limit-rate</c> write is part way. The rate limiter says how many
/// bytes it had already written, the handler reports them, and the timeout message's count equals the bytes in the
/// file, as curl 8.23.0 prints (<c>-m 3 --limit-rate 10k</c>: 30750 in the message, in <c>%{size_download}</c> and in the file).
/// </summary>
[TestClass]
public sealed class MaxTimeWatchdogFtpBytesReceivedTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task WriteAsync_CancelledAfterTwoPieces_SaysHowManyBytesAreInTheDestinationAndTheTimeoutMessageNamesThem()
    {
        FakeTimeProvider clock = new(Start);
        using CancellingAfterWritesStream destination = new(writesBeforeCancelling: 2);
        using RateLimitedStream limited = new(destination, 10, clock);
        HandFiredTimeProvider watchdogClock = new();
        using MaxTimeWatchdog watchdog = new(TimeSpan.FromSeconds(3), watchdogClock);
        ITransferProgress progress = watchdog.WatchProgress(NoTransferProgress.Instance);
        progress.ReportTransferStarted();

        OutputWriteCancelledException cancelled = await Assert.ThrowsExactlyAsync<OutputWriteCancelledException>(
            async () => await limited.WriteAsync(new byte[35], destination.Token));
        progress.ReportDownloaded(cancelled.BytesAccepted, 35);
        watchdogClock.Advance(TimeSpan.FromSeconds(3));
        watchdogClock.Fire();

        Assert.AreEqual(20, cancelled.BytesAccepted);
        Assert.AreEqual(20, destination.Length);
        Assert.AreEqual(cancelled.BytesAccepted, destination.Length);
        Assert.AreEqual("Operation timed out after 3000 milliseconds with 20 out of 35 bytes received", watchdog.Failure.ErrorMessage);
    }

    [TestMethod]
    public async Task WriteAsync_CancelledBeforeAnyPieceWasWritten_ThrowsThePlainCancellation()
    {
        using CancellationTokenSource source = new();
        await source.CancelAsync();
        using RateLimitedStream limited = new(new MemoryStream(), 10, new FakeTimeProvider(Start));

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await limited.WriteAsync(new byte[35], source.Token));

        Assert.IsNotInstanceOfType<OutputWriteCancelledException>(cancelled);
    }

    [TestMethod]
    public void Failure_AfterTheHandlerReportedTheBytesAPartialWriteAccepted_NamesThemInTheMessageAndTheCount()
    {
        HandFiredTimeProvider clock = new();
        using MaxTimeWatchdog watchdog = new(TimeSpan.FromSeconds(3), clock);
        ITransferProgress progress = watchdog.WatchProgress(NoTransferProgress.Instance);
        progress.ReportTransferStarted();
        progress.ReportDownloaded(30750, 3000000);
        clock.Advance(TimeSpan.FromSeconds(3));
        clock.Fire();

        TransferResult failure = watchdog.Failure;

        Assert.AreEqual("Operation timed out after 3000 milliseconds with 30750 out of 3000000 bytes received", failure.ErrorMessage);
        Assert.AreEqual(30750, failure.BytesTransferred);
    }

    /// <summary>A destination that cancels its token after a number of writes, as <c>-m</c> passing during a rate wait does.</summary>
    private sealed class CancellingAfterWritesStream(int writesBeforeCancelling) : MemoryStream
    {
        private readonly CancellationTokenSource source = new();

        private int writes;

        public CancellationToken Token => source.Token;

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await base.WriteAsync(buffer, cancellationToken);
            if (++writes == writesBeforeCancelling)
            {
                await source.CancelAsync();
            }
        }

        protected override void Dispose(bool disposing)
        {
            source.Dispose();
            base.Dispose(disposing);
        }
    }
}
