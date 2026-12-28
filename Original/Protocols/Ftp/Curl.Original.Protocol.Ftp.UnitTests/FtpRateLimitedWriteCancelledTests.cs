using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-266 (BL-6226): <c>-m</c> passing while a rate-limited (<c>--limit-rate</c>) write of a download is part way
/// counts the pieces already written, so the bytes the timeout message names equal the bytes in the file, as curl
/// 8.23.0 was measured (<c>-m 3 --limit-rate 10k</c>: 30750 in the message, in <c>%{size_download}</c> and in the file).
/// </summary>
[TestClass]
public sealed class FtpRateLimitedWriteCancelledTests
{
    private const string Url = "ftp://127.0.0.1:20961/file.txt";

    private const string Passive = "220 Recorder ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n"
        + "229 Entering Extended Passive Mode (|||40001|)\r\n200 Type set\r\n213 100\r\n150 Opening data connection\r\n";

    [TestMethod]
    public async Task ExecuteAsync_WriteCancelledAfterPartOfAReadWasWritten_ReportsThePartAsDownloadedAndKeepsCancelling()
    {
        var progress = new RecordingProgress();
        var output = new CancellingAfterStream(accepted: 30);

        await Assert.ThrowsExactlyAsync<OutputWriteCancelledException>(() => FtpRun.ExecuteAsync(
            Url,
            Passive,
            new string('x', 100),
            adjust: context => new TransferContext { Url = context.Url, Output = output, Progress = progress }));

        CollectionAssert.AreEqual(new[] { (0L, (long?)100), (30L, (long?)100) }, progress.Downloaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_WriteCancelledWithMoreAcceptedThanTheReadHeld_ReportsNoMoreThanTheRead()
    {
        var progress = new RecordingProgress();
        var output = new CancellingAfterStream(accepted: 500);

        await Assert.ThrowsExactlyAsync<OutputWriteCancelledException>(() => FtpRun.ExecuteAsync(
            Url,
            Passive,
            new string('x', 100),
            adjust: context => new TransferContext { Url = context.Url, Output = output, Progress = progress }));

        CollectionAssert.AreEqual(new[] { (0L, (long?)100), (100L, (long?)100) }, progress.Downloaded);
    }

    /// <summary>An output that takes <c>accepted</c> bytes of the first write and is then cancelled, as a rate-limited one is.</summary>
    private sealed class CancellingAfterStream(int accepted) : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new OutputWriteCancelledException(accepted, new OperationCanceledException());
    }
}
