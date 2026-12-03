using Curl.Api.EngineContracts;
using Curl.Api.Codes;
using Curl.Conformance.UnitProgram.Transport;

namespace Curl.Conformance.UnitProgram.UnitTests.Transport;

[TestClass]
public sealed class HeldEasyTransferTests
{
    [TestMethod]
    public async Task PerformAsync_Cancelled_EndsWithTheCancellation()
    {
        HeldEasyTransfer transfer = new();
        using CancellationTokenSource cancellation = new();

        ValueTask<CurlCode> perform = transfer.PerformAsync(cancellation.Token);
        Assert.IsFalse(perform.IsCompleted);
        await cancellation.CancelAsync();

        await Assert.ThrowsExactlyAsync<TaskCanceledException>(async () => await perform);
        await transfer.DisposeAsync();
    }

    [TestMethod]
    public void EverythingAMultiHandleDoesNotAskOfARunningTransfer_IsNotSupported()
    {
        HeldEasyTransfer transfer = new();

        Assert.ThrowsExactly<NotSupportedException>(() => transfer.Info);
        Assert.ThrowsExactly<NotSupportedException>(() => transfer.ErrorText);
        Assert.ThrowsExactly<NotSupportedException>(() => transfer.Headers);
        Assert.ThrowsExactly<NotSupportedException>(() => transfer.WebSocket);
        Assert.ThrowsExactly<NotSupportedException>(() => transfer.Connection);
        Assert.ThrowsExactly<NotSupportedException>(() => transfer.Duplicate());
        Assert.ThrowsExactly<NotSupportedException>(() => transfer.Reset());
        Assert.ThrowsExactly<NotSupportedException>(() => transfer.Pause(CurlPause.All));
        Assert.ThrowsExactly<NotSupportedException>(() => transfer.UpkeepAsync(CancellationToken.None));
    }
}
