using Curl.Protocol.Abstractions;

namespace Curl.Quic;

[TestClass]
public sealed class QuicTestLiveChannelTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ReceiveAsync_FailureQueuedAsTheWaitingReceiveIsCancelled_IsLeftForTheNextReceive()
    {
        QuicTestServer server = new();
        await using QuicTestLiveChannel channel = new(server);
        IOException queued = new("queued");

        for (int attempt = 0; attempt < 1000; attempt++)
        {
            using CancellationTokenSource cancellation = new();
            Task<DatagramReceived> cancelled = channel.ReceiveAsync(new byte[1], cancellation.Token).AsTask();
            cancellation.Cancel();
            channel.FailNextReceive(queued);

            await Assert.ThrowsAsync<OperationCanceledException>(() => cancelled);
            IOException thrown = await Assert.ThrowsExactlyAsync<IOException>(
                () => channel.ReceiveAsync(new byte[1], TestContext.CancellationToken).AsTask());
            Assert.AreSame(queued, thrown);
        }
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ReceiveAsync_ReceivesBroken_EveryReceiveFails()
    {
        QuicTestServer server = new();
        await using QuicTestLiveChannel channel = new(server);
        IOException broken = new("broken");

        channel.BreakReceives(broken);

        for (int attempt = 0; attempt < 3; attempt++)
        {
            IOException thrown = await Assert.ThrowsExactlyAsync<IOException>(
                () => channel.ReceiveAsync(new byte[1], TestContext.CancellationToken).AsTask());
            Assert.AreSame(broken, thrown);
        }
    }
}
