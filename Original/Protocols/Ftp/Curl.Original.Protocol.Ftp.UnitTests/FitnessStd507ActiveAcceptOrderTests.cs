using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-507, item 5: <c>-P - ftp://H/az.txt</c> against a server that connects back before it answers <c>RETR</c>
/// (<c>vsftpd</c>). curl 8.24.0 on Linux (<c>curlimages/curl:8.24.0</c> sharing the server's network) writes
/// <c>Ready to accept data connection from server</c>, <c>Connection accepted from server</c> and <c>Established 2nd
/// connection</c> right after <c>&gt; RETR</c> and before <c>&lt; 150</c>, with no <c>Data conn was not available
/// immediately</c>; the Windows build writes them after <c>Getting file with size</c> as before. The platform is the
/// handler's <see cref="FtpProtocolHandler.AcceptsDataConnectionBeforeTransferReply" />, so both orders run here.
/// </summary>
[TestClass]
public sealed class FitnessStd507ActiveAcceptOrderTests
{
    private const string Script =
        "220 Recorder ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n" +
        "200 EPRT command successful\r\n200 Type set\r\n213 5\r\n150 Opening BINARY mode data connection\r\n226 Transfer complete\r\n";

    private const string NotAvailable = "Data conn was not available immediately";

    private const string Ready = "Ready to accept data connection from server";

    private const string Accepted = "Connection accepted from server";

    private const string GettingFile = "Getting file with size: 5";

    private static readonly IPEndPoint Listening = new(IPAddress.Loopback, 39725);

    [TestMethod]
    public async Task ExecuteAsync_ServerConnectsBeforeTheReplyWhereCurlAcceptsEarly_WritesTheAcceptLinesBeforeGettingFile()
    {
        string[] lines = await InfoAsync(acceptsBeforeReply: true, new ScriptedPendingConnection(Listening, Connected()));

        int ready = Array.IndexOf(lines, Ready);
        Assert.IsGreaterThanOrEqualTo(0, ready);
        Assert.AreEqual(Accepted, lines[ready + 1]);
        Assert.StartsWith("Established 2nd connection", lines[ready + 2]);
        Assert.IsLessThan(Array.IndexOf(lines, GettingFile), ready);
        Assert.DoesNotContain(NotAvailable, lines);
        Assert.AreEqual(1, lines.Count(line => line == Ready));
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerConnectsBeforeTheReplyWhereCurlAcceptsLate_WritesTheAcceptLinesAfterGettingFile()
    {
        string[] lines = await InfoAsync(acceptsBeforeReply: false, new ScriptedPendingConnection(Listening, Connected()));

        int notAvailable = Array.IndexOf(lines, NotAvailable);
        Assert.IsGreaterThan(Array.IndexOf(lines, GettingFile), notAvailable);
        Assert.AreEqual(Ready, lines[notAvailable + 1]);
        Assert.AreEqual(Accepted, lines[notAvailable + 2]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerConnectsOnlyAfterTheReplyWhereCurlAcceptsEarly_WritesTheAcceptLinesAfterGettingFile()
    {
        string[] lines = await InfoAsync(acceptsBeforeReply: true, new CompletesWhenCancelledPendingConnection(Listening, Connected()));

        int notAvailable = Array.IndexOf(lines, NotAvailable);
        Assert.IsGreaterThan(Array.IndexOf(lines, GettingFile), notAvailable);
        Assert.AreEqual(Ready, lines[notAvailable + 1]);
        Assert.AreEqual(Accepted, lines[notAvailable + 2]);
    }

    private static ConnectResult Connected() =>
        ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes("hello")) { RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 37685) });

    private static async Task<string[]> InfoAsync(bool acceptsBeforeReply, IPendingConnection pending)
    {
        var events = new RecordingTransferEvents();
        var controlWithEndPoint = new ScriptedConnection(Encoding.Latin1.GetBytes(Script)) { LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 55129) };
        var context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1:20964/az.txt"), Output = new MemoryStream() },
            mutable =>
            {
                mutable.Events = events;
                mutable.FtpPort = "-";
                mutable.FtpAcceptTimeout = TimeSpan.FromSeconds(5);
            });
        var handler = new FtpProtocolHandler(
            new QueuedConnector(ConnectResult.Connected(controlWithEndPoint)),
            new QueuedListener(ListenResult.Listening(pending)),
            new QueuedTlsProvider())
        {
            AcceptsDataConnectionBeforeTransferReply = acceptsBeforeReply,
        };

        TransferResult result = await handler.ExecuteAsync(context);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        return [.. events.Info];
    }

    /// <summary>
    /// A pending connection whose accept finishes with the connection only once it is cancelled, as a server that
    /// connects just as the transfer command's reply arrives leaves it.
    /// </summary>
    private sealed class CompletesWhenCancelledPendingConnection(IPEndPoint localEndPoint, ConnectResult accepted) : IPendingConnection
    {
        public EndPoint LocalEndPoint => localEndPoint;

        public bool HasConnectionWaiting => false;

        public async ValueTask<ConnectResult> AcceptAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            return accepted;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
