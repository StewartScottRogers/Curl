using Curl.Original.Protocol.Http.Fakes;

namespace Curl.Original.Protocol.Http;

[TestClass]
public sealed class ZzOrderProof
{
    [TestMethod]
    [DataRow("old, bytes buffered first")]
    [DataRow("old, call first")]
    [DataRow("new, bytes buffered before the await")]
    [DataRow("new, read pending long before the push")]
    public async Task Order(string order)
    {
        PushedBytesConnection connection = new();
        ReadAheadConnectionStream stream = new(connection);
        byte[] second = [0, 0, 2, 0, 0, 0, 0, 0, 1, 7, 8];
        connection.Push(second[..3]);
        await stream.ReadTowardsNextFrameAsync(CancellationToken.None);
        using CancellationTokenSource cancellation = new();
        Task waiting = stream.ReadTowardsNextFrameAsync(cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => waiting);
        Task? joined = order.StartsWith("new", StringComparison.Ordinal) ? stream.ReadTowardsNextFrameAsync(CancellationToken.None) : null;
        if (order.EndsWith("long before the push", StringComparison.Ordinal))
        {
            await Task.Delay(300);
        }

        connection.Push(second[3..10]);
        if (order.EndsWith("first", StringComparison.Ordinal) && order.Contains("buffered", StringComparison.Ordinal) || order.EndsWith("await", StringComparison.Ordinal))
        {
            await Task.Delay(300);
        }

        await (joined ?? stream.ReadTowardsNextFrameAsync(CancellationToken.None)).WaitAsync(TimeSpan.FromSeconds(5));
    }
}
