using Curl.Api.Callbacks;

namespace Curl.Engine;

/// <summary>
/// Pins BL-6866: <see cref="SocketCallbackConnection.WriteWithoutBlockingAsync" /> reaches the connection it wraps, so a
/// connect-only <c>curl_ws_send</c> over a socket an open-socket callback supplied stops where that socket does.
/// </summary>
[TestClass]
public sealed class SocketCallbackConnectionWriteWithoutBlockingTests
{
    [TestMethod]
    public async Task WriteWithoutBlockingAsync_OnTheWrapper_TakesWhatTheInnerConnectionTakes()
    {
        LimitedWriteConnection inner = new() { Room = 2 };
        SocketCallbackConnection connection = new(inner, new CurlSocketCloser(new CurlSocket(3), null));

        int taken = await connection.WriteWithoutBlockingAsync(new byte[] { 1, 2, 3 }, CancellationToken.None);

        Assert.AreEqual(2, taken);
        CollectionAssert.AreEqual(new byte[] { 1, 2 }, inner.Written);
    }
}
