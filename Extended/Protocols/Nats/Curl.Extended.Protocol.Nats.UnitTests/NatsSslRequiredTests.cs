using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Nats;

/// <summary>Checks that <c>--ssl-reqd</c> on <c>nats://</c> gives TLS the server offers, or sends nothing (ADR-1704, EXT-264).</summary>
[TestClass]
public sealed class NatsSslRequiredTests
{
    private const string Refused = "Requested SSL level failed: nats:// cannot give the TLS --ssl-reqd requires; use natss://";

    [TestMethod]
    public async Task ExecuteAsync_ServerOffersNoTls_FailsWithExit64AndSendsNothing()
    {
        ScriptedConnection plain = ScriptedConnection.Of("INFO {}\r\n");
        UpgradingTlsProvider tls = new(ScriptedConnection.Of());

        TransferResult result = await RunAsync(new ScriptedConnector(ConnectResult.Connected(plain)), tls);

        Assert.AreEqual(CurlExitCode.UseSslFailed, result.ExitCode);
        Assert.AreEqual(Refused, result.ErrorMessage);
        Assert.AreEqual(string.Empty, plain.Sent);
        Assert.IsNull(tls.Upgraded);
        Assert.IsTrue(plain.IsDisposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesWithoutInfo_FailsAndSendsNothing()
    {
        ScriptedConnection plain = ScriptedConnection.Of();

        TransferResult result = await RunAsync(new ScriptedConnector(ConnectResult.Connected(plain)), new UpgradingTlsProvider(ScriptedConnection.Of()));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(string.Empty, plain.Sent);
    }

    [TestMethod]
    [DataRow("tls_required")]
    [DataRow("tls_available")]
    public async Task ExecuteAsync_ServerOffersTls_UpgradesBeforeSendingThePassword(string offer)
    {
        ScriptedConnection plain = ScriptedConnection.Of($"INFO {{\"{offer}\":true}}\r\n");
        ScriptedConnection secured = ScriptedConnection.Of("PONG\r\n");
        UpgradingTlsProvider tls = new(secured);

        TransferResult result = await RunAsync(new ScriptedConnector(ConnectResult.Connected(plain)), tls);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(string.Empty, plain.Sent);
        Assert.AreSame(plain, tls.Upgraded);
        StringAssert.Contains(secured.Sent, "\"tls_required\":true");
        StringAssert.Contains(secured.Sent, "\"pass\":\"bpw\"");
    }

    [TestMethod]
    public async Task ExecuteAsync_NoTlsProvider_FailsWithExit64BeforeConnecting()
    {
        ScriptedConnector connector = new(ConnectResult.Connected(ScriptedConnection.Of()));

        TransferResult result = await RunAsync(connector, null);

        Assert.AreEqual(CurlExitCode.UseSslFailed, result.ExitCode);
        Assert.AreEqual(Refused, result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    private static async Task<TransferResult> RunAsync(IConnector connector, ITlsProvider? tls) =>
        await new NatsProtocolHandler(connector, () => "_INBOX.t", tls).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("nats://example.com/orders"),
            Output = new MemoryStream(),
            PostData = "x"u8.ToArray(),
            Credentials = new NetworkCredential("bob", "bpw"),
            SslLevel = TransportSecurityLevel.Required,
        });

    private sealed class UpgradingTlsProvider(IConnection secured) : ITlsProvider
    {
        public IConnection? Upgraded { get; private set; }

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken)
        {
            Upgraded = plaintext;
            return ValueTask.FromResult(ConnectResult.Connected(secured));
        }
    }
}
