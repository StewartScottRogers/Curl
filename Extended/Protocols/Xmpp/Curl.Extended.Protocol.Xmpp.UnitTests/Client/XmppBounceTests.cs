using System.Net;
using System.Text;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Xmpp.Client;

/// <summary>
/// Checks that a message to a user of another server waits a bounded time for that server's bounce before the stream
/// closes (RFC 6120, 8.3.3.8 and 10.3), so a failed delivery is not reported as sent (BL-6708, ADR-1616).
/// </summary>
[TestClass]
public sealed class XmppBounceTests
{
    private const string Header = "<?xml version='1.0'?><stream:stream xmlns='jabber:client' xmlns:stream='http://etherx.jabber.org/streams' id='s1' from='example.com' version='1.0'>";

    private const string LoggedIn = Header + "<stream:features><mechanisms xmlns='urn:ietf:params:xml:ns:xmpp-sasl'><mechanism>PLAIN</mechanism></mechanisms></stream:features>";

    private const string Success = "<success xmlns='urn:ietf:params:xml:ns:xmpp-sasl'/>";

    private const string BindFeatures = Header + "<stream:features><bind xmlns='urn:ietf:params:xml:ns:xmpp-bind'/></stream:features>";

    private const string BindResult = "<iq type='result' id='bind'><bind xmlns='urn:ietf:params:xml:ns:xmpp-bind'><jid>juliet@example.com/r</jid></bind></iq>";

    private const string Close = "</stream:stream>";

    private const string Bounce = "<message type='error' to='juliet@example.com/r' from='romeo@example.net'><error type='cancel'><remote-server-not-found xmlns='urn:ietf:params:xml:ns:xmpp-stanzas'/></error></message>";

    [TestMethod]
    public async Task ExecuteAsync_RemoteServerBouncesTheMessage_FailsNamingTheCondition()
    {
        ScriptedXmppConnection connection = Script(false, Bounce);

        TransferResult result = await ExecuteAsync(connection, "xmpp://example.com/romeo@example.net", new CountingTimeProvider(fires: false));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("XMPP stanza error: remote-server-not-found", result.ErrorMessage);
        Assert.IsFalse(connection.WrittenText.Contains(Close));
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerEndsTheStreamWithAnErrorWhileWaiting_FailsNamingTheStreamError()
    {
        ScriptedXmppConnection connection = Script(false, "<stream:error><host-unknown xmlns='urn:ietf:params:xml:ns:xmpp-streams'/></stream:error>");

        TransferResult result = await ExecuteAsync(connection, "xmpp://example.com/romeo@example.net", new CountingTimeProvider(fires: false));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerSaysNothingForTheWholeWindow_SucceedsAndClosesTheStream()
    {
        CountingTimeProvider clock = new(fires: true);
        ScriptedXmppConnection connection = Script(true);

        TransferResult result = await ExecuteAsync(connection, "xmpp://example.com/romeo@example.net/phone@home", clock);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(XmppClientFlow.BounceWindow, clock.LastDueTime);
        Assert.AreEqual(Close, connection.WrittenText.Last());
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerSendsOtherStanzasThenClosesBeforeTheWindowEnds_Succeeds()
    {
        ScriptedXmppConnection connection = Script(false, "<presence/>", Close);

        TransferResult result = await ExecuteAsync(connection, "xmpp://example.com/romeo@example.net", new CountingTimeProvider(fires: false));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("xmpp://example.com/romeo@example.com")]
    [DataRow("xmpp://example.com/romeo@EXAMPLE.com/phone")]
    [DataRow("xmpp://example.com/example.com")]
    public async Task ExecuteAsync_MessageToTheServersOwnDomain_DoesNotWait(string url)
    {
        CountingTimeProvider clock = new(fires: true);

        TransferResult result = await ExecuteAsync(Script(true), url, clock);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(0, clock.TimersCreated);
    }

    [TestMethod]
    public async Task ExecuteAsync_MessageToTheServersOwnDomainAnswersAfterTheClose_ReadsAndChecksEveryStanzaUntilTheServerCloses()
    {
        TransferResult quiet = await ExecuteAsync(Script(false, "<presence/>", Close), "xmpp://example.com/romeo@example.com", TimeProvider.System);
        TransferResult refused = await ExecuteAsync(Script(false, "<presence/>", Bounce, Close), "xmpp://example.com/romeo@example.com", TimeProvider.System);

        Assert.AreEqual(CurlExitCode.Ok, quiet.ExitCode, quiet.ErrorMessage);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, refused.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_MessageWithoutARecipient_DoesNotWait()
    {
        CountingTimeProvider clock = new(fires: true);

        TransferResult result = await ExecuteAsync(Script(true), "xmpp://example.com/?message;body=x", clock);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(0, clock.TimersCreated);
    }

    private static ScriptedXmppConnection Script(bool waitsForStreamClose, params string[] afterTheMessage) =>
        new([.. new[] { LoggedIn, Success, BindFeatures, BindResult }.Concat(afterTheMessage).Select(Encoding.UTF8.GetBytes)]) { WaitsForStreamClose = waitsForStreamClose };

    private static ValueTask<TransferResult> ExecuteAsync(ScriptedXmppConnection connection, string url, TimeProvider clock) =>
        new XmppProtocolHandler(new ScriptedXmppConnector(ConnectResult.Connected(connection)), new ScriptedTlsProvider(ConnectResult.Refused("no tls")))
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse(url),
                Output = new MemoryStream(),
                Credentials = new NetworkCredential("juliet", "secret"),
                PostData = Encoding.UTF8.GetBytes("hi"),
                TimeProvider = clock,
            });

    /// <summary>A clock whose timers fire at once or never, and which counts the timers it makes.</summary>
    private sealed class CountingTimeProvider(bool fires) : TimeProvider
    {
        public int TimersCreated { get; private set; }

        public TimeSpan LastDueTime { get; private set; }

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            TimersCreated++;
            LastDueTime = dueTime;
            if (fires)
            {
                callback(state);
            }

            return new NoTimer();
        }

        private sealed class NoTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
