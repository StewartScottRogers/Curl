using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.Options;
using Curl.Api.Options.Network;

namespace Curl.Engine;

/// <summary>A transfer a connection limit holds back fails after its connect timeout, as curl 8.24.0 case 1924 (BL-6820).</summary>
public sealed partial class ManagedMultiTransferTests
{
    [TestMethod]
    public async Task PerformAsync_TransferQueuedByConnectionLimit_FailsWithOperationTimedOutAfterItsConnectTimeout()
    {
        SteppedClock time = new();
        await using ManagedMultiTransfer multi = NewMulti(time);
        multi.Options = new MultiOptions { MaxTotalConnections = 1 };
        ControlledEasyTransfer busy = To("http://a.example/");
        ControlledEasyTransfer queued = To("http://a.example/");
        queued.Options = queued.Options with { Network = queued.Options.Network with { ConnectTimeout = TimeSpan.FromMilliseconds(200) } };
        multi.Add(busy);
        multi.Add(queued);

        await multi.PerformAsync(CancellationToken.None);
        time.Advance(TimeSpan.FromMilliseconds(199));
        await multi.PerformAsync(CancellationToken.None);
        bool doneEarly = multi.TryReadInfo(out _, out _);
        (CurlMultiCode, long) timeoutBefore = multi.GetTimeout();
        time.Advance(TimeSpan.FromMilliseconds(1));
        long waitTimer = multi.WaitTimerMilliseconds();
        await multi.PerformAsync(CancellationToken.None);
        bool done = multi.TryReadInfo(out CurlMultiMessage? message, out _);

        Assert.IsFalse(doneEarly);
        Assert.AreEqual((CurlMultiCode.Ok, 1L), timeoutBefore);
        Assert.AreEqual(0L, waitTimer);
        Assert.IsTrue(done);
        Assert.AreEqual(new CurlMultiMessage(CurlMultiMessageType.Done, queued, CurlCode.OperationTimedOut), message);
        Assert.AreEqual(0, queued.PerformCount);
        Assert.AreEqual(1, busy.PerformCount);
    }

    [TestMethod]
    public async Task PerformAsync_QueuedTransferWithOverallTimeoutShorterThanConnectTimeout_FailsAtTheOverallTimeout()
    {
        SteppedClock time = new();
        await using ManagedMultiTransfer multi = NewMulti(time);
        multi.Options = new MultiOptions { MaxTotalConnections = 1 };
        ControlledEasyTransfer queued = WithTimeout(TimeSpan.FromSeconds(2));
        queued.Options = queued.Options with { Network = new EasyNetworkOptions { Url = "http://a.example/", ConnectTimeout = TimeSpan.FromSeconds(10) } };
        multi.Add(To("http://a.example/"));
        multi.Add(queued);

        await multi.PerformAsync(CancellationToken.None);
        time.Advance(TimeSpan.FromSeconds(2));
        await multi.PerformAsync(CancellationToken.None);

        Assert.IsTrue(multi.TryReadInfo(out CurlMultiMessage? message, out _));
        Assert.AreEqual(CurlCode.OperationTimedOut, message.Result);
    }

    [TestMethod]
    public async Task GetTimeout_QueuedTransferThatHasTimedOut_NoLongerCountsItsQueuedTime()
    {
        SteppedClock time = new();
        await using ManagedMultiTransfer multi = NewMulti(time);
        multi.Options = new MultiOptions { MaxTotalConnections = 1 };
        ControlledEasyTransfer queued = To("http://a.example/");
        queued.Options = queued.Options with { Network = queued.Options.Network with { ConnectTimeout = TimeSpan.FromMilliseconds(200) } };
        multi.Add(To("http://a.example/"));
        multi.Add(queued);
        await multi.PerformAsync(CancellationToken.None);
        time.Advance(TimeSpan.FromMilliseconds(200));
        await multi.PerformAsync(CancellationToken.None);
        multi.TryReadInfo(out _, out _);

        (CurlMultiCode, long) timeout = multi.GetTimeout();

        Assert.AreEqual(CurlMultiCode.Ok, timeout.Item1);
        Assert.AreNotEqual(0L, timeout.Item2);
    }

    [TestMethod]
    public async Task GetTimeout_AddedTransferNotYetMovedOn_HasNoQueuedTimeToCount()
    {
        await using ManagedMultiTransfer multi = NewMulti(new SteppedClock());
        multi.Options = new MultiOptions { MaxTotalConnections = 1 };
        multi.Add(To("http://a.example/"));
        await multi.PerformAsync(CancellationToken.None);
        multi.Add(To("http://a.example/"));

        (CurlMultiCode, long) timeout = multi.GetTimeout();

        Assert.AreEqual(CurlMultiCode.Ok, timeout.Item1);
    }

    [TestMethod]
    public async Task PerformAsync_QueuedTransferWithOverallTimeoutLongerThanConnectTimeout_FailsAtTheConnectTimeout()
    {
        SteppedClock time = new();
        await using ManagedMultiTransfer multi = NewMulti(time);
        multi.Options = new MultiOptions { MaxTotalConnections = 1 };
        ControlledEasyTransfer queued = WithTimeout(TimeSpan.FromSeconds(10));
        queued.Options = queued.Options with { Network = new EasyNetworkOptions { Url = "http://a.example/", ConnectTimeout = TimeSpan.FromSeconds(2) } };
        multi.Add(To("http://a.example/"));
        multi.Add(queued);

        await multi.PerformAsync(CancellationToken.None);
        time.Advance(TimeSpan.FromMilliseconds(1999));
        await multi.PerformAsync(CancellationToken.None);
        bool doneBefore = multi.TryReadInfo(out _, out _);
        time.Advance(TimeSpan.FromMilliseconds(1));
        await multi.PerformAsync(CancellationToken.None);

        Assert.IsFalse(doneBefore);
        Assert.IsTrue(multi.TryReadInfo(out CurlMultiMessage? message, out _));
        Assert.AreEqual(CurlCode.OperationTimedOut, message.Result);
    }

    [TestMethod]
    public async Task PerformAsync_QueuedTransferWithNoConnectTimeout_IsHeldBeforeCurlsThreeHundredSecondDefaultAndFailsAtIt()
    {
        SteppedClock time = new();
        await using ManagedMultiTransfer multi = NewMulti(time);
        multi.Options = new MultiOptions { MaxTotalConnections = 1 };
        ControlledEasyTransfer queued = To("http://a.example/");
        multi.Add(To("http://a.example/"));
        multi.Add(queued);

        await multi.PerformAsync(CancellationToken.None);
        time.Advance(TimeSpan.FromSeconds(299));
        await multi.PerformAsync(CancellationToken.None);
        bool doneBefore = multi.TryReadInfo(out _, out _);
        (CurlMultiCode, long) pendingBefore = multi.GetInfo(CurlMultiInfo.TransfersPending);
        time.Advance(TimeSpan.FromSeconds(1));
        await multi.PerformAsync(CancellationToken.None);

        Assert.IsFalse(doneBefore);
        Assert.AreEqual((CurlMultiCode.Ok, 1L), pendingBefore);
        Assert.IsTrue(multi.TryReadInfo(out CurlMultiMessage? message, out _));
        Assert.AreEqual(CurlCode.OperationTimedOut, message.Result);
    }

    // A clock whose timestamps move only when a test advances them.
    private sealed class SteppedClock : TimeProvider
    {
        private long ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks;

        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddTicks(ticks);

        public void Advance(TimeSpan by) => ticks += by.Ticks;
    }
}
