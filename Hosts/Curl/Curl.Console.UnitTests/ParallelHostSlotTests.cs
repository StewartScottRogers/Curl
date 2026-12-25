namespace Curl.Console;

/// <summary>Pins <see cref="ParallelHostSlot" />: a transfer gives its place at its host up for a retry wait and takes it again after (BL-6401).</summary>
[TestClass]
public sealed class ParallelHostSlotTests
{
    private const string Url = "http://h.test/x";

    [TestMethod]
    public async Task LeaveForRetry_ThenReenter_StartsTheWaiterDuringTheWaitAndHoldsThePlaceAgain()
    {
        ParallelHostQueue hosts = new(maxPerHost: 1, parallelImmediate: false);
        await hosts.WaitForHostAsync(Url, CancellationToken.None);
        ParallelHostSlot slot = new(hosts, Url, speaksHttp2FromTheStart: false, CancellationToken.None);
        Task waiter = hosts.WaitForHostAsync(Url, CancellationToken.None);
        Assert.IsFalse(waiter.IsCompleted);

        slot.LeaveForRetry();
        Assert.IsTrue(waiter.IsCompleted, "the waiter starts as the retry wait begins");

        Task reentered = slot.ReenterAsync();
        Assert.IsFalse(reentered.IsCompleted, "the retried attempt waits behind the waiter, which holds the host");
        hosts.Leave(Url);
        hosts.StartReleased();
        await reentered;
    }

    [TestMethod]
    public async Task Reenter_PlaceStillHeld_DoesNothing()
    {
        ParallelHostQueue hosts = new(maxPerHost: 1, parallelImmediate: false);
        await hosts.WaitForHostAsync(Url, CancellationToken.None);
        ParallelHostSlot slot = new(hosts, Url, speaksHttp2FromTheStart: false, CancellationToken.None);

        await slot.ReenterAsync();

        Task other = hosts.WaitForHostAsync(Url, CancellationToken.None);
        Assert.IsFalse(other.IsCompleted, "the place is still counted once");
    }

    [TestMethod]
    public async Task Leave_AfterLeaveForRetry_GivesNothingBackTwice()
    {
        ParallelHostQueue hosts = new(maxPerHost: 2, parallelImmediate: true);
        await hosts.WaitForHostAsync(Url, CancellationToken.None);
        await hosts.WaitForHostAsync(Url, CancellationToken.None);
        ParallelHostSlot slot = new(hosts, Url, speaksHttp2FromTheStart: false, CancellationToken.None);
        slot.LeaveForRetry();

        slot.Leave(connectionStayedOpen: false, failed: true);

        Task third = hosts.WaitForHostAsync(Url, CancellationToken.None);
        Task fourth = hosts.WaitForHostAsync(Url, CancellationToken.None);
        Assert.IsTrue(third.IsCompleted, "one place was freed");
        Assert.IsFalse(fourth.IsCompleted, "only one place was freed");
    }

    [TestMethod]
    public async Task Leave_PlaceHeld_GivesItUp()
    {
        ParallelHostQueue hosts = new(maxPerHost: 1, parallelImmediate: true);
        await hosts.WaitForHostAsync(Url, CancellationToken.None);
        ParallelHostSlot slot = new(hosts, Url, speaksHttp2FromTheStart: false, CancellationToken.None);
        Task waiter = hosts.WaitForHostAsync(Url, CancellationToken.None);
        Assert.IsFalse(waiter.IsCompleted, "the waiter queues while the slot holds the only place");

        slot.Leave(connectionStayedOpen: true, failed: false);
        hosts.StartReleased();

        Assert.IsTrue(waiter.IsCompletedSuccessfully, "the waiter got the place the slot gave up");
        await waiter;
    }
}
