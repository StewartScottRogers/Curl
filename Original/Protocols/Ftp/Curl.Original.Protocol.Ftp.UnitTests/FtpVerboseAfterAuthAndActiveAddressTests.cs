using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins BL-7517 as curl 8.24.0 does it: no <c>&gt; USER</c> line for the command that follows an accepted <c>AUTH</c>, and
/// <c>Hostname H was found in DNS cache</c> before <c>EPRT</c> from the second active transfer of a run on.
/// </summary>
[TestClass]
public sealed class FtpVerboseAfterAuthAndActiveAddressTests
{
    private const string Url = "ftp://127.0.0.1:18437/a.txt";
    private const string LoggedIn = "331 pass\r\n230 in\r\n";
    private const string Active = "257 \"/\"\r\n200 EPRT ok\r\n200 ok\r\n213 5\r\n150 opening\r\n226 done\r\n221 bye\r\n";
    private const string Cached = "Hostname 127.0.0.1 was found in DNS cache";

    private static readonly IPEndPoint ControlLocal = new(IPAddress.Loopback, 55129);

    private static ScriptedConnection Control(string replies) =>
        new(Encoding.Latin1.GetBytes(replies)) { LocalEndPoint = ControlLocal };

    [TestMethod]
    public async Task ExecuteAsync_AuthAccepted_LeavesTheUserCommandOutOfTheVerboseLines()
    {
        ScriptedConnection control = Control("220 ready\r\n234 ok\r\n");
        ScriptedConnection secured = Control(LoggedIn + "200 ok\r\n200 ok\r\n257 \"/\"\r\n");
        var events = new RecordingTransferEvents();
        TransferContext context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() },
            mutable =>
            {
                mutable.SslLevel = TransportSecurityLevel.Required;
                mutable.Events = events;
            });

        await new FtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(control)), new QueuedListener(), new QueuedTlsProvider(ConnectResult.Connected(secured))).ExecuteAsync(context);

        StringAssert.StartsWith(Encoding.Latin1.GetString(secured.Sent), "USER anonymous\r\nPASS ");
        Assert.IsFalse(events.Transcript.Any(line => line.Contains("USER ", StringComparison.Ordinal)));
        Assert.IsTrue(events.Transcript.Any(line => line.Contains("PASS ", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow(1, true)]
    [DataRow(61, false)]
    public async Task ExecuteAsync_SecondActiveTransfer_NamesTheAddressFoundInTheCacheForAMinute(int secondsBetween, bool isCached)
    {
        var clock = new SteppingTimeProvider();
        var listener = new QueuedListener(ListenResult.Listening(Pending()), ListenResult.Listening(Pending()));
        var handler = new FtpProtocolHandler(
            new QueuedConnector(ConnectResult.Connected(Control("220 ready\r\n" + LoggedIn + Active)), ConnectResult.Connected(Control("220 ready\r\n" + LoggedIn + Active))),
            listener,
            new QueuedTlsProvider());

        List<string> first = await RunActiveAsync(handler, clock);
        clock.Advance(TimeSpan.FromSeconds(secondsBetween));
        List<string> second = await RunActiveAsync(handler, clock);

        CollectionAssert.DoesNotContain(first, Cached);
        Assert.AreEqual(isCached, second.Contains(Cached));
    }

    private static ScriptedPendingConnection Pending() =>
        new(new IPEndPoint(IPAddress.Loopback, 56703), ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes("hello"))));

    private static async Task<List<string>> RunActiveAsync(FtpProtocolHandler handler, TimeProvider clock)
    {
        var events = new RecordingTransferEvents();
        TransferContext context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() },
            mutable =>
            {
                mutable.FtpPort = "-";
                mutable.TimeProvider = clock;
                mutable.Events = events;
            });

        TransferResult result = await handler.ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        return events.Info;
    }
}
