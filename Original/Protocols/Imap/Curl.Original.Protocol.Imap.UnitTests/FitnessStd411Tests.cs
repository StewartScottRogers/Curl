using System.Net;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-411: a server that never answers <c>LOGOUT</c> is waited for two seconds, not 120, and the wait never
/// replaces the transfer's own result with a timeout.
/// </summary>
[TestClass]
public sealed class FitnessStd411Tests
{
    private const string Opening = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n";

    private static async Task<(TransferResult Result, string Sent)> RunAsync(string url, string replies)
    {
        var connection = new StallingConnection(Opening + replies);
        var handler = new ImapProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(url), Output = Stream.Null, TimeProvider = new ExpiredTimersClock() });
        return (StampedTimings.Without(result), connection.SentText);
    }

    [TestMethod]
    [Timeout(20000)]
    public async Task ExecuteAsync_LogoutNeverAnswered_StillSucceeds()
    {
        (TransferResult result, string sent) = await RunAsync("imap://127.0.0.1:18411/", "* LIST (\\HasNoChildren) \"/\" INBOX\r\nA002 OK LIST completed\r\n");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsTrue(sent.EndsWith("LOGOUT\r\n", StringComparison.Ordinal));
    }

    [TestMethod]
    [Timeout(20000)]
    public async Task ExecuteAsync_SelectRefusedAndLogoutNeverAnswered_KeepsTheLoginDeniedCode()
    {
        (TransferResult result, string sent) = await RunAsync("imap://127.0.0.1:18411/INBOX/;UID=1", "A002 NO no such mailbox\r\n");

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.IsTrue(sent.EndsWith("LOGOUT\r\n", StringComparison.Ordinal));
    }

    [TestMethod]
    [Timeout(20000)]
    public async Task ShutDownAsync_LogoutNeverAnswered_ReturnsOnceTheLimitPasses()
    {
        var connection = new StallingConnection(string.Empty);
        var clock = new ExpiredTimersClock();
        var kept = new ImapKeptConnection(connection, string.Empty, 'A', clock) { LogsOutOnShutDown = true };

        await kept.ShutDownAsync(CancellationToken.None);

        Assert.AreEqual("A001 LOGOUT\r\n", connection.SentText);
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
