using System.Net;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Pins STD-529 for Imap: a reused connection adds no <c>%{certs}</c>, and a refused certificate's
/// failure carries what the server sent, over implicit TLS and after <c>STARTTLS</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd529CertificateListTests
{
    private static readonly byte[] Certificate = [1, 2, 3];

    [TestMethod]
    public async Task ExecuteAsync_ReusedConnection_ReportsNoCertificates()
    {
        var connection = new ScriptedConnection(Bytes("* OK ready\r\n", "* CAPABILITY IMAP4rev1\r\nA001 OK done\r\n", "A002 OK LOGIN completed\r\n", "* LIST () \"/\" INBOX\r\nA003 OK LIST completed\r\n", "* BYE Logging out\r\nA004 OK LOGOUT completed\r\n"));
        var connect = ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null), peerCertificates: [Certificate], isReused: true);

        TransferResult result = await RunAsync(TransportSecurityLevel.None, connect, new QueuedTlsProvider());

        Assert.AreEqual(0, result.Report!.PeerCertificates.Count);
    }

    [TestMethod]
    public async Task ExecuteAsync_ImplicitTlsRefused_ReportsTheFailuresCertificates()
    {
        var refused = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "refused").WithPeerCertificates([Certificate]);

        TransferResult result = await RunAsync(TransportSecurityLevel.None, refused, new QueuedTlsProvider());

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        CollectionAssert.AreEqual(Certificate, result.Report!.PeerCertificates.Single().ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_STARTTLSRefused_ReportsTheFailuresCertificates()
    {
        var plaintext = new ScriptedConnection(Bytes("* OK ready\r\n", "* CAPABILITY IMAP4rev1 STARTTLS\r\nA001 OK done\r\n", "A002 OK Begin TLS negotiation now\r\n"));
        var refused = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "refused").WithPeerCertificates([Certificate]);

        TransferResult result = await RunAsync(TransportSecurityLevel.Required, ConnectResult.Connected(plaintext), new QueuedTlsProvider(refused));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        CollectionAssert.AreEqual(Certificate, result.Report!.PeerCertificates.Single().ToArray());
    }

    private static async Task<TransferResult> RunAsync(TransportSecurityLevel level, ConnectResult connect, QueuedTlsProvider tls)
    {
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18143/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("user", "secret"),
            SslLevel = level,
        };

        return await new ImapProtocolHandler(new QueuedConnector(connect), tls).ExecuteAsync(context);
    }

    private static byte[][] Bytes(params string[] reads) => [.. reads.Select(Encoding.Latin1.GetBytes)];
}
