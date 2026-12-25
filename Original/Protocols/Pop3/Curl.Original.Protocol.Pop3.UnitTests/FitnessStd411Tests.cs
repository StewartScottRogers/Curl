using System.Net;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// STD-411: a server that never answers <c>QUIT</c> is waited for two seconds, not 120, and the wait never
/// replaces the transfer's own result with a timeout.
/// </summary>
[TestClass]
public sealed class FitnessStd411Tests
{
    private const string Opening = "+OK POP3 ready <1.2@localhost>\r\n+OK Capability list follows\r\nUSER\r\nSASL PLAIN LOGIN\r\n.\r\n";

    private static async Task<(TransferResult Result, string Sent)> RunAsync(string url, string replies)
    {
        var connection = new StallingConnection(Opening + replies);
        var handler = new Pop3ProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(url), Output = Stream.Null, TimeProvider = new ExpiredTimersClock() });
        return (StampedTimings.Without(result), connection.SentText);
    }

    [TestMethod]
    [Timeout(20000)]
    public async Task ExecuteAsync_QuitNeverAnswered_StillSucceeds()
    {
        (TransferResult result, string sent) = await RunAsync("pop3://127.0.0.1:18411/1", "+OK 3 octets\r\nhi\r\n.\r\n");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsTrue(sent.EndsWith("QUIT\r\n", StringComparison.Ordinal));
    }

    [TestMethod]
    [Timeout(20000)]
    public async Task ExecuteAsync_RetrRefusedAndQuitNeverAnswered_KeepsTheWeirdReplyCode()
    {
        (TransferResult result, string sent) = await RunAsync("pop3://127.0.0.1:18411/1", "-ERR no such message\r\n");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.IsTrue(sent.EndsWith("QUIT\r\n", StringComparison.Ordinal));
    }

    [TestMethod]
    [Timeout(20000)]
    public async Task ShutDownAsync_QuitNeverAnswered_ReturnsOnceTheLimitPasses()
    {
        var connection = new StallingConnection(string.Empty);
        var clock = new ExpiredTimersClock();
        var kept = new Pop3KeptConnection(connection, string.Empty, clock) { QuitsOnShutDown = true };

        await kept.ShutDownAsync(CancellationToken.None);

        Assert.AreEqual("QUIT\r\n", connection.SentText);
        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(2) }, clock.DueTimes, "curl 8.24.0 waits two seconds (BL-7058)");
    }

    /// <summary>A clock whose timers have already fired, so a limit built on it is over as soon as it starts.</summary>
    private sealed class ExpiredTimersClock : TimeProvider
    {
        public List<TimeSpan> DueTimes { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            DueTimes.Add(dueTime);
            callback(state);
            return new SpentTimer();
        }
    }

    private sealed class SpentTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A scripted server that, once its script is spent, keeps the socket open and answers nothing.</summary>
    private sealed class StallingConnection(string script) : IConnection
    {
        private readonly ScriptedConnection inner = new(Encoding.Latin1.GetBytes(script));

        public string SentText => Encoding.Latin1.GetString(inner.Sent);

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            int read = await inner.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            return read;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
