using System.Globalization;
using Curl.Testing;
using static Curl.Quic.QuicLossRecoveryTests;

namespace Curl.Quic;

[TestClass]
public sealed class QuicPacerTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void TimeUntilSend_BurstSpent_WaitsForTheBucketToRefillAtTheWindowOverTheRtt()
    {
        Diagnostics.Arrange("max datagram size", 1200);
        Diagnostics.Arrange("congestion window", 12000);
        Diagnostics.Arrange("smoothed rtt ms", 100);
        Diagnostics.Arrange("burst datagrams", QuicPacer.BurstDatagrams);
        QuicPacer pacer = new(1200);
        for (var packet = 0; packet < QuicPacer.BurstDatagrams; packet++)
        {
            Assert.AreEqual(TimeSpan.Zero, pacer.TimeUntilSend(TimeSpan.Zero, 1200, 12000, Ms(100)));
            pacer.OnPacketSent(TimeSpan.Zero, 1200, 12000, Ms(100));
        }

        // RFC 9002 section 7.7: 1.25 x 12000 bytes per 100 ms is 150000 bytes a second, so 1200 bytes take 8 ms.
        var afterBurst = pacer.TimeUntilSend(TimeSpan.Zero, 1200, 12000, Ms(100));
        var afterRefill = pacer.TimeUntilSend(Ms(8), 1200, 12000, Ms(100));
        Diagnostics.Act("wait after burst ms", Text(afterBurst));
        Diagnostics.Act("wait 8 ms later ms", Text(afterRefill));
        Diagnostics.Assert("wait after burst ms", 8, Text(afterBurst));
        Assert.AreEqual(8, afterBurst.TotalMilliseconds, 1e-6);
        Diagnostics.Assert("wait 8 ms later ms", 0, Text(afterRefill));
        Assert.AreEqual(TimeSpan.Zero, afterRefill);
    }

    [TestMethod]
    public void TimeUntilSend_LongIdle_HoldsNoMoreThanTheBurst()
    {
        Diagnostics.Arrange("now ms", 60000);
        Diagnostics.Arrange("burst datagrams", QuicPacer.BurstDatagrams);
        QuicPacer pacer = new(1200);

        for (var packet = 0; packet < QuicPacer.BurstDatagrams; packet++)
        {
            pacer.OnPacketSent(Ms(60000), 1200, 12000, Ms(100));
        }

        var wait = pacer.TimeUntilSend(Ms(60000), 1200, 12000, Ms(100));
        Diagnostics.Act("wait ms", Text(wait));
        Diagnostics.Assert("wait is above zero", true, wait > TimeSpan.Zero);
        Assert.IsGreaterThan(TimeSpan.Zero, wait);
    }

    [TestMethod]
    public void TimeUntilSend_RttBelowTheGranularity_PacesAtTheGranularity()
    {
        Diagnostics.Arrange("congestion window", 12000);
        Diagnostics.Arrange("smoothed rtt ms", 0);
        QuicPacer pacer = new(1200);
        pacer.OnPacketSent(TimeSpan.Zero, 12000, 12000, TimeSpan.Zero);

        // 1.25 x 12000 bytes per millisecond: 1200 bytes take 0.08 ms.
        var wait = pacer.TimeUntilSend(TimeSpan.Zero, 1200, 12000, TimeSpan.Zero);

        Diagnostics.Act("wait ms", Text(wait));
        Diagnostics.Assert("wait ms (within 0.001)", 0.08, Text(wait));
        Assert.AreEqual(0.08, wait.TotalMilliseconds, 1e-3);
    }

    [TestMethod]
    public void TimeUntilSend_WaitOfOneTimerResolution_SendsAllTheRateFilledInIt()
    {
        Diagnostics.Arrange("congestion window", 13000);
        Diagnostics.Arrange("smoothed rtt ms", 10);
        Diagnostics.Arrange("timer resolution ms", Text(QuicPacer.TimerResolution));
        QuicPacer pacer = new(1200);
        pacer.OnPacketSent(TimeSpan.Zero, 12000, 13000, Ms(10));

        // 1.25 x 13000 bytes per 10 ms is 1625000 bytes a second: 26000 bytes, 21 whole datagrams, in 16 ms.
        // A Windows timer wakes a shorter pacing wait only after about 16 ms; a bucket capped at the
        // 10-datagram burst sent 10 datagrams per wake, under half the rate (BL-6535).
        var sent = 0;
        while (pacer.TimeUntilSend(QuicPacer.TimerResolution, 1200, 13000, Ms(10)) == TimeSpan.Zero)
        {
            pacer.OnPacketSent(QuicPacer.TimerResolution, 1200, 13000, Ms(10));
            sent++;
        }

        Diagnostics.Act("datagrams sent at 16 ms", sent);
        Diagnostics.Assert("datagrams sent at 16 ms", 21, sent);
        Assert.AreEqual(21, sent);
    }

    [TestMethod]
    public void AvailableBytes_PartlySpentThenRefilled_IsWhatTheBucketHolds()
    {
        Diagnostics.Arrange("congestion window / smoothed rtt ms", "12000 / 100");
        QuicPacer pacer = new(1200);
        var full = pacer.AvailableBytes(TimeSpan.Zero, 12000, Ms(100));
        pacer.OnPacketSent(TimeSpan.Zero, 13000, 12000, Ms(100));
        var overspent = pacer.AvailableBytes(TimeSpan.Zero, 12000, Ms(100));

        // 150000 bytes a second refill 1500 bytes in 10 ms.
        var refilled = pacer.AvailableBytes(Ms(10), 12000, Ms(100));
        Diagnostics.Act("full / overspent / 10 ms later", FormattableString.Invariant($"{full} / {overspent} / {refilled}"));
        Diagnostics.Assert("full / overspent / 10 ms later", "12000 / -1000 / 500", FormattableString.Invariant($"{full} / {overspent} / {refilled}"));
        Assert.AreEqual((12000L, -1000L, 500L), (full, overspent, refilled));
    }

    private static string Text(TimeSpan value) => value.TotalMilliseconds.ToString(CultureInfo.InvariantCulture);
}
