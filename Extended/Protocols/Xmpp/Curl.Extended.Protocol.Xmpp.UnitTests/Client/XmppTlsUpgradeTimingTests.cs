using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Xmpp.Client;

/// <summary>EXT-227 (BL-6905): an <c>xmpp://</c> transfer that negotiates STARTTLS reports the clock stamp at which the handshake finished, which the engine prints as <c>%{time_appconnect}</c>.</summary>
[TestClass]
public sealed class XmppTlsUpgradeTimingTests
{
    private const string Header = "<?xml version='1.0'?><stream:stream xmlns='jabber:client' xmlns:stream='http://etherx.jabber.org/streams' id='s1' from='example.com' version='1.0'>";

    private const string StartTlsFeatures = Header + "<stream:features><starttls xmlns='urn:ietf:params:xml:ns:xmpp-tls'/></stream:features>";

    private const string Proceed = "<proceed xmlns='urn:ietf:params:xml:ns:xmpp-tls'/>";

    private const string Success = "<success xmlns='urn:ietf:params:xml:ns:xmpp-sasl'/>";

    private const string BindFeatures = Header + "<stream:features><bind xmlns='urn:ietf:params:xml:ns:xmpp-bind'/></stream:features>";

    private const string BindResult = "<iq type='result' id='bind'><bind xmlns='urn:ietf:params:xml:ns:xmpp-bind'><jid>juliet@example.com/r</jid></bind></iq>";

    private const long HandshakeEndedAt = 7_000_000;

    [TestMethod]
    public async Task ExecuteAsync_StartTlsSucceeds_ReportsWhenTheHandshakeFinished()
    {
        ScriptedXmppConnection secured = new([.. new[] { Header + "<stream:features><mechanisms xmlns='urn:ietf:params:xml:ns:xmpp-sasl'><mechanism>PLAIN</mechanism></mechanisms></stream:features>", Success, BindFeatures, BindResult, "</stream:stream>" }.Select(Encoding.UTF8.GetBytes)]) { FailsWhenDrained = true };

        TransferResult result = await RunAsync(ScriptedXmppConnection.Replaying(StartTlsFeatures, Proceed), "xmpp://example.com/romeo@example.net", new ScriptedTlsProvider(ConnectResult.Connected(secured)));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(HandshakeEndedAt, result.Report!.TlsUpgradeCompletedAt);
    }

    [TestMethod]
    public async Task ExecuteAsync_StartTlsHandshakeFails_ReportsNoHandshakeEnd()
    {
        TransferResult result = await RunAsync(ScriptedXmppConnection.Replaying(StartTlsFeatures, Proceed), "xmpp://example.com/romeo@example.net", new ScriptedTlsProvider(ConnectResult.Failed(CurlExitCode.SslConnectError, "handshake failed")));

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.IsNull(result.Report!.TlsUpgradeCompletedAt);
    }

    private static ValueTask<TransferResult> RunAsync(ScriptedXmppConnection connection, string url, ScriptedTlsProvider tls) =>
        new XmppProtocolHandler(new ScriptedXmppConnector(ConnectResult.Connected(connection)), tls).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("juliet", "secret"),
            PostData = "hi"u8.ToArray(),
            TimeProvider = new FixedClock(),
        });

    private sealed class FixedClock : TimeProvider
    {
        public override long GetTimestamp() => HandshakeEndedAt;
    }
}
