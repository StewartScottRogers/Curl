using System.Text;
using Curl.Api.Callbacks;
using Curl.Console;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// The second zero line curl 8.24.0's meter draws for FTP, on the first one's line, as the transfer phase begins
/// (measured, BL-7215).
/// </summary>
[TestClass]
public sealed class ProgressCountersResetTests
{
    private const string Zero = ProgressMeterLines.ZeroStatusLine;

    private readonly ManualTimeProvider clock = new();

    [TestMethod]
    public void ReportCountersReset_AfterTheTransferStarted_WritesOneMoreZeroLineAtOnceWithNoNewLine()
    {
        StringBuilder live = new();
        TransferProgressRecorder recorder = new(clock, writeLive: text => live.Append(text));
        recorder.ReportTransferStarted();

        recorder.ReportCountersReset();

        Assert.AreEqual(Zero + Zero, recorder.StatusLines);
        Assert.EndsWith(Zero + Zero, live.ToString());
    }

    [TestMethod]
    public void ReportCountersReset_TwoSecondsIn_KeepsTheSpentTime()
    {
        TransferProgressRecorder recorder = new(clock);
        recorder.ReportTransferStarted();
        clock.Advance(2000);

        recorder.ReportCountersReset();

        Assert.EndsWith("00:02              0", recorder.StatusLines);
    }

    [TestMethod]
    public void ReportCountersReset_CallbackAnswersContinue_DrawsTheLineOnTheBuiltInMeter()
    {
        using CancellationTokenSource abort = new();
        using MemoryStream standardError = new();
        CallbackTransferProgress progress = CallbackTransferProgress.Of(
            noProgress: false,
            new EasyCallbackOptions { TransferInfo = (_, _, _, _) => ProgressCallbackResult.Continue },
            abort,
            () => standardError,
            clock)!;
        progress.ReportTransferStarted();

        progress.ReportCountersReset();

        Assert.EndsWith(Zero + Zero, Encoding.UTF8.GetString(standardError.ToArray()));
    }

    [TestMethod]
    public void ReportCountersReset_CallbackAborted_CallsNothingMore()
    {
        using CancellationTokenSource abort = new();
        int calls = 0;
        CallbackTransferProgress progress = new(
            (_, _, _, _) =>
            {
                calls++;
                return 1;
            },
            abort);
        progress.ReportTransferStarted();

        progress.ReportCountersReset();

        Assert.AreEqual(1, calls);
    }
}
