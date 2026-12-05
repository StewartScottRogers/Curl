using System.Net;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins who takes the reply on a control connection kept after the wait for an active-mode data
/// connection timed out: the read that wait left watching for a refusal is still running, and its
/// bytes go to the closing <c>QUIT</c> or to the next transfer (BL-6138, upstream test593).
/// </summary>
[TestClass]
public sealed class FtpKeptConnectionPendingReadTests
{
    private const string Url = "ftp://127.0.0.1:18437/a.txt";

    private static readonly string[] UntilThe150 =
    [
        "220 ready\r\n", "331 Password required\r\n", "230 Logged in\r\n", "257 \"/\" is current directory\r\n",
        "200 EPRT command successful\r\n", "200 Type set\r\n", "213 1\r\n", "150 Opening\r\n",
    ];

    [TestMethod]
    public async Task ShutDownAsync_AfterAnAcceptTimeout_TakesTheQuitReplyTheWaitsReadReceives()
    {
        QueuedReadConnection control = await TimeOutAcceptingAsync();

        Task shutDown = control.Session!.ShutDownAsync(CancellationToken.None).AsTask();
        control.Deliver("221 B");
        control.Deliver("ye\r\n");
        await shutDown.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.EndsWith("QUIT\r\n", control.Sent);
    }

    [TestMethod]
    public async Task ShutDownAsync_AfterAnAcceptTimeoutAndTheWholeReplyInOneRead_ReadsNoMore()
    {
        QueuedReadConnection control = await TimeOutAcceptingAsync();

        Task shutDown = control.Session!.ShutDownAsync(CancellationToken.None).AsTask();
        control.Deliver("221 Bye\r\n");
        await shutDown.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.EndsWith("QUIT\r\n", control.Sent);
    }

    [TestMethod]
    public async Task ShutDownAsync_AfterAnAcceptTimeoutAndTheServerClosing_ReadsNoMore()
    {
        QueuedReadConnection control = await TimeOutAcceptingAsync();

        Task shutDown = control.Session!.ShutDownAsync(CancellationToken.None).AsTask();
        control.Deliver(string.Empty);
        await shutDown.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.EndsWith("QUIT\r\n", control.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReusingTheConnectionAfterAnAcceptTimeout_ReadsTheReplyTheWaitsReadReceives()
    {
        QueuedReadConnection control = await TimeOutAcceptingAsync();

        Task<TransferResult> second = ReuseAsync(control, CancellationToken.None);
        control.Deliver("550 No EPRT here\r\n");
        control.Deliver("550 No PORT here\r\n");
        TransferResult result = await second.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual(CurlExitCode.FtpPortFailed, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReusingTheConnectionWithTheReadStillPending_EndsWhenItsOwnTokenIsCancelled()
    {
        QueuedReadConnection control = await TimeOutAcceptingAsync();
        using var secondLimit = new CancellationTokenSource();

        Task<TransferResult> second = ReuseAsync(control, secondLimit.Token);
        Assert.IsFalse(second.IsCompleted);
        await secondLimit.CancelAsync();

        // The cancellation leaves the handler, as under -m, for the engine to report as a time-out.
        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(() => second.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.AreEqual(secondLimit.Token, cancelled.CancellationToken);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReusingTheConnectionAfterTheFirstTransfersTokenIsCancelled_ReadsTheReplyThePendingReadDelivers()
    {
        using var firstLimit = new CancellationTokenSource();
        QueuedReadConnection control = await TimeOutAcceptingAsync(firstLimit.Token);
        await firstLimit.CancelAsync();

        Task<TransferResult> second = ReuseAsync(control, CancellationToken.None);
        control.Deliver("550 No EPRT here\r\n");
        control.Deliver("550 No PORT here\r\n");
        TransferResult result = await second.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.AreEqual(CurlExitCode.FtpPortFailed, result.ExitCode);
    }

    private static Task<TransferResult> ReuseAsync(QueuedReadConnection control, CancellationToken cancellationToken)
    {
        var context = new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), FtpPort = "-", CancellationToken = cancellationToken };
        var connector = new QueuedConnector(ConnectResult.Connected(control, null, isReused: true));

        return new FtpProtocolHandler(connector, ListenerNeverConnectedTo(), new QueuedTlsProvider()).ExecuteAsync(context).AsTask();
    }

    // Twice: a refused EPRT listens again before PORT.
    private static QueuedListener ListenerNeverConnectedTo() =>
        new([.. Enumerable.Range(52274, 2).Select(port => ListenResult.Listening(new ScriptedPendingConnection(new IPEndPoint(IPAddress.Loopback, port), null)))]);

    private static async Task<QueuedReadConnection> TimeOutAcceptingAsync(CancellationToken cancellationToken = default)
    {
        var control = new QueuedReadConnection(UntilThe150);
        var context = new TransferContext
        {
            CancellationToken = cancellationToken,
            Url = CurlUrl.Parse(Url),
            Output = new MemoryStream(),
            FtpPort = "-",
            TimeProvider = new OneDueTimeTimeProvider(TimeSpan.FromSeconds(8)),
            FtpAcceptTimeout = TimeSpan.FromSeconds(8),
        };
        var connector = new QueuedConnector(ConnectResult.Connected(control));

        TransferResult result = await new FtpProtocolHandler(connector, ListenerNeverConnectedTo(), new QueuedTlsProvider()).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.FtpAcceptTimeout, result.ExitCode);
        return control;
    }
}
