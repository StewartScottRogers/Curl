using System.Net;

namespace Curl.Protocol.Abstractions;

/// <summary>STD-439: <see cref="ServerResponseRead" /> bounds a control read with curl's server response timeout.</summary>
[TestClass]
public sealed class ServerResponseReadTests
{
    [TestMethod]
    public async Task ReadAsync_ServerAnswersInTime_ReturnsTheBytesRead()
    {
        var connection = new HangingConnection(answer: 3);

        int read = await ServerResponseRead.ReadAsync(connection, new byte[8], TimeSpan.FromSeconds(60), TimeProvider.System, CancellationToken.None);

        Assert.AreEqual(3, read);
    }

    [TestMethod]
    public async Task ReadAsync_ServerNeverAnswers_ThrowsTheServerResponseTimeout()
    {
        var connection = new HangingConnection(answer: null);

        ServerResponseTimeoutException timedOut = await Assert.ThrowsExactlyAsync<ServerResponseTimeoutException>(
            async () => await ServerResponseRead.ReadAsync(connection, new byte[8], TimeSpan.FromMilliseconds(1), TimeProvider.System, CancellationToken.None));

        Assert.AreEqual("server response timeout", timedOut.Message);
    }

    [TestMethod]
    public async Task ReadAsync_TransferCancelledFirst_ThrowsTheCancellationNotTheTimeout()
    {
        var connection = new HangingConnection(answer: null);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsExactlyAsync<TaskCanceledException>(
            async () => await ServerResponseRead.ReadAsync(connection, new byte[8], TimeSpan.FromSeconds(60), TimeProvider.System, cancelled.Token));
    }

    [TestMethod]
    public async Task ReadAsync_NoTimeoutAndTheServerAnswers_ReturnsTheBytesRead()
    {
        int read = await ServerResponseRead.ReadAsync(new HangingConnection(answer: 5), new byte[8], Timeout.InfiniteTimeSpan, TimeProvider.System, CancellationToken.None);

        Assert.AreEqual(5, read);
    }

    private sealed class HangingConnection(int? answer) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (answer is { } count)
            {
                return count;
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
