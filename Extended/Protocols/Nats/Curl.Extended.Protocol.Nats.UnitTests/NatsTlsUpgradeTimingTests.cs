using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Nats;

/// <summary>EXT-227 (BL-6905): a <c>natss://</c> transfer reports the clock stamp at which its in-stream TLS handshake finished, which the engine prints as <c>%{time_appconnect}</c>.</summary>
[TestClass]
public sealed class NatsTlsUpgradeTimingTests
{
    private const string TlsInfo = "INFO {\"server_id\":\"x\",\"tls_required\":true,\"max_payload\":1024}\r\n";

    private const long HandshakeEndedAt = 7_000_000;

    [TestMethod]
    public async Task ExecuteAsync_TlsUpgradeSucceeds_ReportsWhenTheHandshakeFinished()
    {
        TransferResult result = await RunAsync("natss://example.com/orders", ScriptedConnection.Of(TlsInfo), new Tls(ConnectResult.Connected(ScriptedConnection.Of("PONG\r\n"))));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(HandshakeEndedAt, result.Report!.TlsUpgradeCompletedAt);
    }

    [TestMethod]
    public async Task ExecuteAsync_LoginRefusedAfterTheUpgrade_StillReportsWhenTheHandshakeFinished()
    {
        TransferResult result = await RunAsync("natss://example.com/orders", ScriptedConnection.Of(TlsInfo), new Tls(ConnectResult.Connected(ScriptedConnection.Of("-ERR 'Authorization Violation'\r\n"))));

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual(HandshakeEndedAt, result.Report!.TlsUpgradeCompletedAt);
    }

    [TestMethod]
    public async Task ExecuteAsync_TlsUpgradeFails_ReportsNoHandshakeEnd()
    {
        TransferResult result = await RunAsync("natss://example.com/orders", ScriptedConnection.Of(TlsInfo), new Tls(ConnectResult.Failed(CurlExitCode.SslConnectError, "handshake failed")));

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.IsNull(result.Report?.TlsUpgradeCompletedAt);
    }

    [TestMethod]
    public async Task ExecuteAsync_PlainNats_ReportsNoHandshakeEnd()
    {
        TransferResult result = await RunAsync("nats://example.com/orders", ScriptedConnection.Of("INFO {\"server_id\":\"x\",\"max_payload\":1024}\r\n", "PONG\r\n"), new Tls(ConnectResult.Refused("never used")));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNull(result.Report!.TlsUpgradeCompletedAt);
    }

    private static async Task<TransferResult> RunAsync(string url, IConnection first, ITlsProvider tls) =>
        await new NatsProtocolHandler(new ScriptedConnector(ConnectResult.Connected(first)), () => "_INBOX.t", tls).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            PostData = "hi"u8.ToArray(),
            Credentials = new NetworkCredential("alice", "wrong"),
            TimeProvider = new FixedClock(),
        });

    private sealed class Tls(ConnectResult result) : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) => ValueTask.FromResult(result);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override long GetTimestamp() => HandshakeEndedAt;
    }
}
