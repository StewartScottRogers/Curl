using System.Text;
using Curl.Console;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins the combined progress meter of a <c>-Z</c> run against curl 8.21.0 (Schannel), measured on
/// 2026-09-28 with <c>curl -Z http://127.0.0.1:18521/a http://127.0.0.1:18521/b</c> against
/// <c>Record-CurlExchange.ps1 -Connections 2 -ResponseDelayMilliseconds 1500</c>, each answer ten bytes
/// (BL-521 Notes): the manual clock replays the measured draws.
/// </summary>
[TestClass]
public sealed class ParallelProgressMeterTests
{
    private const string Header = "DL% UL%  Dled  Uled  Xfers  Live Total     Current  Left    Speed";

    private const string StartLine = "\r--  --      0     0     2     1                                 0      ";

    private const string IdleLine = "\r--  --      0     0     2     1           00:00:01              0      ";

    private const string FirstEndedLine = "\r--  --     10     0     2     1           00:00:01              6      ";

    private const string SecondIdleLine = "\r--  --     10     0     2     1           00:00:02              3      ";

    private const string FinalLine = "\r100 --     20     0     2     0  00:00:03 00:00:03              6     ";

    private static readonly string NewLine = Environment.NewLine;

    private readonly ManualTimerTimeProvider clock = new();

    private readonly StringBuilder written = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void DrawFinal_TwoTransfersAsMeasured_WritesTheHeaderAMidRunLineAndTheFinalLine()
    {
        Diagnostics.Arrange("transfers", "two of ten bytes each; the first ends at 1.51 s, the second at 3 s, final draw at 3.07 s");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress first = meter.AddTransfer();
        ParallelTransferProgress second = meter.AddTransfer();
        first.MarkLive();

        meter.DrawIfDue();
        clock.Advance(1000);
        clock.Advance(510);
        first.ReportDownloaded(10, 10);
        first.End();
        second.MarkLive();
        clock.Advance(1000);
        clock.Advance(490);
        second.ReportDownloaded(10, 10);
        second.End();
        clock.Advance(70);
        meter.DrawFinal();
        string expected = Header + NewLine + StartLine + IdleLine + FirstEndedLine + SecondIdleLine + FinalLine + NewLine;
        Diagnostics.Act("meter output", Neutral(written.ToString()));

        Diagnostics.Diff("meter output", Neutral(expected), Neutral(written.ToString()));
        Assert.AreEqual(
            expected,
            written.ToString());
    }

    [TestMethod]
    public void DrawFinal_ResumedRetriesKeepingBytes_CountsTheWholeFileOnce()
    {
        Diagnostics.Arrange("transfer", "26 bytes of which 5 and then 6 were kept by two retried attempts, the last attempt receiving 15 (upstream case 3040); each attempt reports only what its own response still has to send (26, 21 and 15 bytes)");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        transfer.MarkLive();
        transfer.ReportDownloaded(5, 26);
        transfer.ResetForRetry(5);
        transfer.ReportDownloaded(6, 21);
        transfer.ResetForRetry(6);
        transfer.ReportDownloaded(15, 15);
        transfer.End();

        meter.DrawFinal();
        string finalLine = written.ToString().TrimEnd('\r', '\n').Split('\r')[^1];
        Diagnostics.Act("final line", Neutral(finalLine));

        Diagnostics.Assert("first columns of the final line", "100 --     26     0     1     0", finalLine[.."100 --     26     0     1     0".Length]);
        Assert.AreEqual(26L, transfer.Downloaded);
        Assert.AreEqual(11L, transfer.RetainedDownloaded);
        StringAssert.StartsWith(finalLine, "100 --     26     0     1     0");
    }

    [TestMethod]
    public void ReportDownloaded_AfterKeptBytes_AddsThemToAKnownTotalOnly()
    {
        Diagnostics.Arrange("transfer", "11 bytes kept by earlier attempts, then an attempt whose response still has 15 bytes to send (upstream case 3040)");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        transfer.ResetForRetry(11);

        transfer.ReportDownloaded(4, 15);
        long knownTotal = transfer.DownloadTotal;
        transfer.ReportDownloaded(4, 0);
        long zeroTotal = transfer.DownloadTotal;
        transfer.ReportDownloaded(4, null);

        Diagnostics.Act("totals", $"{knownTotal} {zeroTotal} {transfer.DownloadTotal}");
        Assert.AreEqual(26L, knownTotal);
        Assert.AreEqual(0L, zeroTotal);
        Assert.AreEqual(0L, transfer.DownloadTotal);
    }

    [TestMethod]
    public void ResetForRetry_BetweenAttempts_ForgetsTheAttemptsSizesButKeepsTheKeptBytes()
    {
        Diagnostics.Arrange("transfer", "an attempt that received 8 of 20 bytes and 4 of a 10 byte upload, 5 of them kept");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        transfer.ReportDownloaded(8, 20);
        transfer.ReportUploaded(4, 10);

        transfer.ResetForRetry(5);

        Diagnostics.Assert("downloaded", 5L, transfer.Downloaded);
        Assert.AreEqual(5L, transfer.Downloaded);
        Assert.AreEqual(0L, transfer.DownloadTotal);
        Assert.AreEqual(0L, transfer.Uploaded);
        Assert.AreEqual(0L, transfer.UploadTotal);
    }

    [TestMethod]
    public void DrawIfDue_TransferBindingItsInterface_DrawsNothingUntilItEnds()
    {
        Diagnostics.Arrange("transfer", "one binding --interface for 2.7 s, then failing without reporting itself started");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        transfer.MarkLive(bindsInterface: true);

        meter.DrawIfDue();
        clock.Advance(1000);
        clock.Advance(1000);
        clock.Advance(700);
        int writtenWhileBinding = written.Length;
        transfer.End();
        Diagnostics.Act("characters written while binding", writtenWhileBinding);
        Diagnostics.Act("meter output", Neutral(written.ToString()));

        string expected = Header + NewLine + "\r--  --      0     0     1     0           00:00:02              0      ";
        Diagnostics.Assert("characters written while binding", 0, writtenWhileBinding);
        Diagnostics.Diff("meter output", Neutral(expected), Neutral(written.ToString()));
        Assert.AreEqual(0, writtenWhileBinding);
        Assert.AreEqual(expected, written.ToString());
    }

    [TestMethod]
    public void ReportTransferStarted_TransferThatBoundItsInterface_DrawsTheHeldLine()
    {
        Diagnostics.Arrange("transfer", "one binding --interface for 1.5 s, then past connect");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        transfer.MarkLive(bindsInterface: true);
        meter.DrawIfDue();
        clock.Advance(1500);

        transfer.ReportTransferStarted();
        Diagnostics.Act("meter output", Neutral(written.ToString()));

        string expected = Header + NewLine + "\r--  --      0     0     1     1           00:00:01              0      ";
        Diagnostics.Diff("meter output", Neutral(expected), Neutral(written.ToString()));
        Assert.AreEqual(expected, written.ToString());
    }

    [TestMethod]
    public void DrawIfDue_WithinHalfASecondOfTheLastDraw_DrawsNothing()
    {
        Diagnostics.Arrange("draws", "one at 0 ms, one at 500 ms, one at 501 ms");
        using ParallelProgressMeter meter = NewMeter();
        meter.DrawIfDue();
        int afterFirst = written.Length;

        clock.Advance(500);
        meter.DrawIfDue();
        Diagnostics.Act("characters written by the draw at 500 ms", written.Length - afterFirst);

        Diagnostics.Assert("characters written by the draw at 500 ms", 0, written.Length - afterFirst);
        Assert.AreEqual(afterFirst, written.Length);
        clock.Advance(1);
        meter.DrawIfDue();
        Diagnostics.Act("characters written by the draw at 501 ms", written.Length - afterFirst);
        Assert.IsGreaterThan(afterFirst, written.Length);
    }

    [TestMethod]
    public void DrawIfDue_KnownSizeHalfReceived_EstimatesTotalAndLeftTime()
    {
        Diagnostics.Arrange("transfer", "5 of 10 bytes received after 1 s");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        transfer.MarkLive();

        clock.Advance(1000);
        transfer.ReportDownloaded(5, 10);
        Diagnostics.Act("meter output", Neutral(written.ToString()));

        const string expectedEnd = "\r 50 --      5     0     1     1  00:00:02 00:00:01 00:00:01     5      ";
        Diagnostics.Assert("meter output ends with", Neutral(expectedEnd), Neutral(written.ToString()));
        StringAssert.EndsWith(
            written.ToString(),
            expectedEnd);
    }

    [TestMethod]
    public void DrawIfDue_UploadOfKnownSize_ShowsItsPercentAndTheHigherSpeed()
    {
        Diagnostics.Arrange("transfer", "50 of 100 bytes uploaded after 1 s");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        transfer.MarkLive();

        clock.Advance(1000);
        transfer.ReportUploaded(50, 100);
        Diagnostics.Act("meter output", Neutral(written.ToString()));

        const string expectedEnd = "\r--   50     0    50     1     1           00:00:01             50      ";
        Diagnostics.Assert("meter output ends with", Neutral(expectedEnd), Neutral(written.ToString()));
        StringAssert.EndsWith(
            written.ToString(),
            expectedEnd);
    }

    [TestMethod]
    public void DrawIfDue_UploadOfKnownSizeUpdatedTwice_CountsItsSizeOnce()
    {
        Diagnostics.Arrange("transfer", "50 of 100 bytes uploaded after 1 s, all 100 after 1.6 s");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        transfer.MarkLive();
        clock.Advance(1000);
        transfer.ReportUploaded(50, 100);

        clock.Advance(600);
        transfer.ReportUploaded(100, 100);
        string output = written.ToString();
        string lastLine = Neutral(output[output.LastIndexOf('\r')..]);
        Diagnostics.Act("last meter line", lastLine);

        // A total counted on every update would be 200 bytes, so the line would read 50%.
        Diagnostics.Assert("last meter line starts with", "\\r--  100   ", lastLine);
        StringAssert.StartsWith(lastLine, "\\r--  100   ");
    }

    [TestMethod]
    public void DrawIfDue_OneUploadOfKnownSizeBesideOneOfUnknownSize_ShowsNoUploadPercent()
    {
        Diagnostics.Arrange("transfers", "one uploading 50 of 100 bytes, one with no upload size known");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress known = meter.AddTransfer();
        ParallelTransferProgress unknown = meter.AddTransfer();
        known.MarkLive();
        unknown.MarkLive();
        clock.Advance(1000);

        known.ReportUploaded(50, 100);
        string output = written.ToString();
        string lastLine = Neutral(output[output.LastIndexOf('\r')..]);
        Diagnostics.Act("last meter line", lastLine);

        // A run is known only when every transfer's size is known; any-known would show 50%.
        Diagnostics.Assert("last meter line starts with", "\\r--  --   ", lastLine);
        StringAssert.StartsWith(lastLine, "\\r--  --   ");
    }

    [TestMethod]
    public void DrawIfDue_TenSamplesTaken_MeasuresTheSpeedOverTheLastTen()
    {
        Diagnostics.Arrange("samples", "ten draws 600 ms apart, then 6000 bytes of unknown size");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        for (int draw = 0; draw < 10; draw++)
        {
            meter.DrawIfDue();
            clock.Advance(600);
        }

        transfer.ReportDownloaded(6000, null);
        string output = written.ToString();
        string lastLine = Neutral(output[output.LastIndexOf('\r')..]);
        Diagnostics.Act("last meter line", lastLine);

        // 6000 bytes over the 5.4 s since the second sample, not the 6 s since the start.
        Diagnostics.Assert("last meter line ends with", " 1111      ", lastLine);
        StringAssert.EndsWith(written.ToString(), " 1111      ");
    }

    [TestMethod]
    public void DrawIfDue_FewerThanTenSamplesAfterALateStart_MeasuresTheSpeedSinceTheRunStarted()
    {
        Diagnostics.Arrange("transfer", "clock at 10 s when the meter starts; 4000 bytes of unknown size after 1 s");
        clock.Advance(10000);
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();
        transfer.MarkLive();
        meter.DrawIfDue();
        clock.Advance(1000);

        transfer.ReportDownloaded(4000, null);
        clock.Advance(1000);
        string output = written.ToString();
        string lastLine = Neutral(output[output.LastIndexOf('\r')..]);
        Diagnostics.Act("last meter line", lastLine);

        // 4000 bytes over the 2 s since the start, not over the 12 s since an unset sample's time 0.
        Diagnostics.Assert("last meter line ends with", "  2000      ", lastLine);
        StringAssert.EndsWith(lastLine, "  2000      ");
    }

    [TestMethod]
    public void DrawFinal_NoTransfer_WritesTheHeaderAndAFinalZeroLine()
    {
        Diagnostics.Arrange("transfers", "none");
        using ParallelProgressMeter meter = NewMeter();

        meter.DrawFinal();
        string expected = Header + NewLine + "\r--  --      0     0     0     0                                 0     " + NewLine;
        Diagnostics.Act("meter output", Neutral(written.ToString()));

        Diagnostics.Diff("meter output", Neutral(expected), Neutral(written.ToString()));
        Assert.AreEqual(
            expected,
            written.ToString());
    }

    [TestMethod]
    public void Dispose_AfterADraw_StopsTheIdleDraw()
    {
        Diagnostics.Arrange("meter", "drawn once, disposed, then 1 s passes");
        ParallelProgressMeter meter = NewMeter();
        meter.DrawIfDue();
        int afterFirst = written.Length;

        meter.Dispose();
        clock.Advance(1000);
        Diagnostics.Act("characters written after disposal", written.Length - afterFirst);

        Diagnostics.Assert("characters written after disposal", 0, written.Length - afterFirst);
        Assert.AreEqual(afterFirst, written.Length);
    }

    [TestMethod]
    public void ReportTransferStartedAndDone_DrawNothing()
    {
        Diagnostics.Arrange("transfer", "one, reported started and done");
        using ParallelProgressMeter meter = NewMeter();
        ParallelTransferProgress transfer = meter.AddTransfer();

        transfer.ReportTransferStarted();
        transfer.ReportTransferDone();
        Diagnostics.Act("characters written", written.Length);

        Diagnostics.Assert("characters written", 0, written.Length);
        Assert.AreEqual(0, written.Length);
    }

    /// <summary>The meter's text with the platform's line ending and carriage returns spelled out, so the diagnostics read the same everywhere.</summary>
    private static string Neutral(string text) => text.Replace(NewLine, "\\n").Replace("\r", "\\r");

    [TestMethod]
    public void DrawIfDue_HeldUntilTheRunLoop_DrawsNothingUntilDrawFromRunLoop()
    {
        using ParallelProgressMeter meter = NewMeter();
        meter.AddTransfer().MarkLive();
        meter.IsHeldUntilRunLoop = true;

        meter.DrawIfDue();
        string whileHeld = written.ToString();
        meter.DrawFromRunLoop();

        Assert.AreEqual(string.Empty, whileHeld);
        Assert.IsFalse(meter.IsHeldUntilRunLoop);
        Assert.StartsWith(Header, written.ToString());
    }

    private ParallelProgressMeter NewMeter() => new(clock, new WriteGate(), text => written.Append(text));
}
