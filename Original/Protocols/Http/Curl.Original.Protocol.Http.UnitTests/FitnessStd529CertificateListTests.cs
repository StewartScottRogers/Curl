using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-529 for Http: <c>%{certs}</c> are listed at a handshake, so a transfer on a reused
/// connection has none, one retried on a reused connection keeps the earlier attempt's, and a
/// refused certificate's failure carries what the server sent.
/// </summary>
[TestClass]
public sealed class FitnessStd529CertificateListTests
{
    private const string Url = "https://127.0.0.1:18183/a";

    private const string OkHead = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    private const string ChallengeHead = "HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Digest realm=\"r\", nonce=\"n\"\r\nConnection: close\r\nContent-Length: 4\r\n\r\nnope";

    private static readonly ReadOnlyMemory<byte>[] Chain = [new byte[] { 0x30, 0x01 }];

    [TestMethod]
    public async Task ExecuteAsync_ReusedConnection_ReportsNoCertificates()
    {
        var connector = new QueueConnector(Connected(OkHead, isReused: true));

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, null)).ExecuteAsync(Context());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0, result.Report!.PeerCertificates.Count);
    }

    [TestMethod]
    public async Task ExecuteAsync_RetryOnAReusedConnection_KeepsTheEarlierHandshakesCertificates()
    {
        var connector = new QueueConnector(Connected(ChallengeHead, isReused: false), Connected(OkHead, isReused: true));
        var authenticator = new ScriptedAuthenticator(null, "Digest answer");

        TransferResult result = await new HttpProtocolHandler(connector, authenticator).ExecuteAsync(Context());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(1, result.Report!.PeerCertificates.Count);
    }

    [TestMethod]
    public async Task ExecuteAsync_RefusedCertificate_ReportsTheFailuresCertificates()
    {
        var refused = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "refused").WithPeerCertificates(Chain);

        TransferResult result = await new HttpProtocolHandler(new QueueConnector(refused), new ScriptedAuthenticator(null, null)).ExecuteAsync(Context());

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual(1, result.Report!.PeerCertificates.Count);
    }

    private static ConnectResult Connected(string response, bool isReused) =>
        ConnectResult.Connected(new TurnTakingConnection(65536, response), null, peerCertificates: Chain, isReused: isReused);

    private static TransferContext Context() => new() { Url = CurlUrl.Parse(Url), Output = new MemoryStream() };
}
