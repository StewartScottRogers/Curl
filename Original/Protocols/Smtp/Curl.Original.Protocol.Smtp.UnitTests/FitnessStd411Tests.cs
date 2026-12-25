using System.Net;
using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-411: a server that never answers <c>QUIT</c> is waited for two seconds, not 120, and the wait never
/// replaces the transfer's own result with a timeout (curl 8.23.0 exits 0 at once, or 55 for a refused <c>RCPT</c>).
/// </summary>
[TestClass]
public sealed class FitnessStd411Tests
{
    private const string Envelope = "220 mock\r\n250-mock\r\n250 AUTH PLAIN LOGIN\r\n250 OK\r\n";

    private static byte[][] Script(string text) => [.. text.Split('|').Select(Encoding.Latin1.GetBytes)];

    private static async Task<(TransferResult Result, string Sent)> RunAsync(string repliesSeparatedByBars)
    {
        var connection = new StallingConnection(Script(repliesSeparatedByBars));
        var handler = new SmtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection, null)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse("smtp://127.0.0.1:18411/h"),
                Output = Stream.Null,
                Upload = new MemoryStream("x\r\n"u8.ToArray()),
                Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"] },
                TimeProvider = new ExpiredTimersClock(),
            });
        return (StampedTimings.Without(result), connection.SentText);
    }

    [TestMethod]
    [Timeout(20000)]
    public async Task ExecuteAsync_QuitNeverAnswered_StillSucceeds()
    {
        (TransferResult result, string sent) = await RunAsync("220 mock\r\n|250-mock\r\n250 AUTH PLAIN LOGIN\r\n|250 OK\r\n|250 OK\r\n|354 go\r\n|250 OK queued\r\n");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsTrue(sent.EndsWith("QUIT\r\n", StringComparison.Ordinal));
    }

    [TestMethod]
    [Timeout(20000)]
    public async Task ExecuteAsync_RcptRefusedAndQuitNeverAnswered_KeepsTheSendError()
    {
        (TransferResult result, string sent) = await RunAsync("220 mock\r\n|250-mock\r\n250 AUTH PLAIN LOGIN\r\n|250 OK\r\n|550 no such user\r\n");

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.IsTrue(sent.EndsWith("QUIT\r\n", StringComparison.Ordinal));
    }

    [TestMethod]
    [Timeout(20000)]
    public async Task ShutDownAsync_QuitNeverAnswered_ReturnsOnceTheLimitPasses()
    {
        var connection = new StallingConnection();
        var clock = new ExpiredTimersClock();
        var kept = new SmtpKeptConnection(connection, string.Empty, clock) { QuitsOnShutDown = true };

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
    private sealed class StallingConnection(params byte[][] reads) : IConnection
    {
        private readonly ScriptedConnection inner = new(reads);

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
