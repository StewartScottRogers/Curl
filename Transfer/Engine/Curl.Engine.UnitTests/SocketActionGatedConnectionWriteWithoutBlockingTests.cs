namespace Curl.Engine;

/// <summary>
/// Pins BL-6872: <see cref="SocketActionGatedConnection.WriteWithoutBlockingAsync" /> asks the connection it wraps at
/// once, without waiting for the writable signal, so a connect-only <c>curl_ws_send</c> answers <c>CURLE_AGAIN</c> on a
/// full socket instead of waiting for the application's poll.
/// </summary>
[TestClass]
public sealed class SocketActionGatedConnectionWriteWithoutBlockingTests
{
    [TestMethod]
    public async Task WriteWithoutBlockingAsync_WithNoWritableSignal_TakesWhatTheInnerConnectionTakesAtOnce()
    {
        LimitedWriteConnection inner = new() { Room = 2 };
        SocketActionGatedConnection connection = new(inner, new TransferSocketWait(TimeProvider.System));

        ValueTask<int> write = connection.WriteWithoutBlockingAsync(new byte[] { 1, 2, 3 }, CancellationToken.None);

        Assert.IsTrue(write.IsCompleted);
        Assert.AreEqual(2, await write);
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, inner.Written);
    }
}
