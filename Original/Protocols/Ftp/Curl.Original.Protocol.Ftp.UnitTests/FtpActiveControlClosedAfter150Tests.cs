using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-265 (BL-6225): in active mode a server that closes the control connection after <c>150</c>
/// without connecting to the data port fails the transfer at once with exit 8 and
/// <c>response reading failed (errno: N)</c>, no <c>QUIT</c> sent, <c>%{response_code}</c> 000,
/// as curl 8.23.0 was measured against a loopback mock with <c>-P 127.0.0.1 -m 20</c>
/// (exit 8 in 0.9 s, <c>[000|1|8]</c>); the port had waited out its accept timeout.
/// </summary>
[TestClass]
public sealed class FtpActiveControlClosedAfter150Tests
{
    private const string LoggedIn = "220 Recorder ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/home/x\" is current directory\r\n"
        + "200 EPRT command successful\r\n200 Type set\r\n213 1\r\n150 opening\r\n";

    private static readonly IPEndPoint Listening = new(IPAddress.Loopback, 52273);

    [TestMethod]
    public async Task ExecuteAsync_ControlClosesAfter150WithoutDataConnection_FailsWithExit8AndNoQuit()
    {
        var pending = new NeverConnectingPendingConnection();

        (TransferResult result, string sent) = await RunAsync(pending);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(FtpTransferMessages.ResponseReadingFailed, result.ErrorMessage);
        Assert.IsFalse(sent.Contains("QUIT", StringComparison.Ordinal));
        Assert.IsTrue(sent.EndsWith("RETR file.txt\r\n", StringComparison.Ordinal));
        Assert.AreEqual(0, result.Report?.ResponseCode);
        Assert.IsTrue(pending.AcceptWasCancelled);
    }

    [TestMethod]
    public async Task ExecuteAsync_ControlClosesAfter150_ReportsCurlsVerboseLines()
    {
        var events = new RecordingTransferEvents();

        await RunAsync(new NeverConnectingPendingConnection(), events);

        CollectionAssert.IsSubsetOf(
            new[] { "Ctrl conn has data while waiting for data conn", FtpTransferMessages.ResponseReadingFailed },
            events.Info);
    }

    private static async Task<(TransferResult Result, string Sent)> RunAsync(IPendingConnection pending, RecordingTransferEvents? events = null)
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(LoggedIn)) { LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 55129) };
        var context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1:20964/file.txt"), Output = new MemoryStream() },
            mutable =>
            {
                mutable.FtpPort = "-";
                if (events is not null)
                {
                    mutable.Events = events;
                }

                // The clock stands still, so the accept limit never passes however slow the computer is.
                mutable.TimeProvider = new SteppingTimeProvider();
                mutable.FtpAcceptTimeout = TimeSpan.FromMinutes(5);
            });
        var handler = new FtpProtocolHandler(
            new QueuedConnector(ConnectResult.Connected(control)),
            new QueuedListener(ListenResult.Listening(pending)),
            new QueuedTlsProvider());

        TransferResult result = await handler.ExecuteAsync(context);

        return (result, Encoding.Latin1.GetString(control.Sent));
    }

    /// <summary>A pending connection the server never connects to: accepting waits until it is cancelled.</summary>
    private sealed class NeverConnectingPendingConnection : IPendingConnection
    {
        public bool AcceptWasCancelled { get; private set; }

        public EndPoint LocalEndPoint => Listening;

        public bool HasConnectionWaiting => false;

        public async ValueTask<ConnectResult> AcceptAsync(CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                AcceptWasCancelled = true;
                throw;
            }

            return ConnectResult.Connected(new ScriptedConnection());
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
