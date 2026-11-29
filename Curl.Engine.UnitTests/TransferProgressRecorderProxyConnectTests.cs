using Curl.Console;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins what <see cref="TransferProgressRecorder" /> draws once a proxy <c>CONNECT</c> request is sent:
/// the zero status line goes to the live writer at once, the <c>-#</c> bar's first call draws nothing and
/// a call 100 ms or more later draws its spinner, as curl 8.21.0 draws them (measured, BL-6139).
/// </summary>
[TestClass]
public sealed class TransferProgressRecorderProxyConnectTests
{
    private const string Zero = ProgressMeterLines.ZeroStatusLine;

    private readonly ManualTimeProvider clock = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void ReportProxyConnectSent_BeforeTheTransferStarted_WritesTheZeroLineOnce()
    {
        List<string> written = [];
        TransferProgressRecorder recorder = new(clock, writeLive: written.Add);

        recorder.ReportTimePassed();
        Assert.AreEqual(0, written.Count);

        recorder.ReportProxyConnectSent();
        recorder.ReportProxyConnectSent();
        recorder.ReportTransferStarted();

        Diagnostics.Assert("written live", Zero, string.Concat(written));
        Assert.IsTrue(recorder.HasProxyConnectBeenSent);
        Assert.AreEqual(1, written.Count);
        Assert.AreEqual(Zero, written[0]);
    }

    [TestMethod]
    public void ReportProxyConnectSent_Unanswered_DrawsTheNextRowAfterTheSecondHasPassed()
    {
        ManualTimerTimeProvider timers = new();
        List<string> written = [];
        TransferProgressRecorder recorder = new(timers, writeLive: written.Add);
        recorder.ReportProxyConnectSent();

        timers.Advance(1000);
        Assert.AreEqual(1, written.Count);

        timers.Advance(100);

        Diagnostics.Assert("writes", 2, written.Count);
        Assert.AreEqual(2, written.Count);
        StringAssert.Contains(written[1], "00:01");
    }

    [TestMethod]
    public void ReportProxyConnectSent_AfterTheTransferStarted_DoesNothing()
    {
        TransferProgressRecorder recorder = new(clock);
        recorder.ReportTransferStarted();

        recorder.ReportProxyConnectSent();

        Diagnostics.Assert("CONNECT sent", false, recorder.HasProxyConnectBeenSent);
        Assert.IsFalse(recorder.HasProxyConnectBeenSent);
    }

    [TestMethod]
    public void ReportProxyConnectSent_WithABar_DrawsTheSpinnerAt100MillisecondsAndNotBefore()
    {
        ProgressBarRecorder bar = new(clock, 0, 79);
        TransferProgressRecorder recorder = new(clock, bar);

        recorder.ReportProxyConnectSent();
        clock.Advance(99);
        recorder.ReportTimePassed();
        Assert.AreEqual(string.Empty, bar.Drawn);

        clock.Advance(1);
        recorder.ReportTimePassed();

        string expected = "\r#=#=#" + new string(' ', 74);
        Diagnostics.Diff("bar", expected, bar.Drawn);
        Assert.IsTrue(bar.HasBeenCalled);
        Assert.AreEqual(expected, bar.Drawn);
    }
}
