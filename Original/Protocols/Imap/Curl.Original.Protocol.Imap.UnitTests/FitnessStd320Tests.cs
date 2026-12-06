using System.Net;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Pins STD-320 for Imap: the transfer's report carries the certificates its server presented, so
/// <c>%{num_certs}</c> and <c>%{certs}</c> are not empty over implicit TLS and after <c>STARTTLS</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd320Tests
{
    private const string ListReply = "* LIST () \"/\" INBOX\r\nA003 OK LIST completed\r\n";

    private const string LogoutReply = "* BYE Logging out\r\nA004 OK LOGOUT completed\r\n";

    private static readonly byte[] LeafCertificate = [1, 2, 3];

    private static readonly byte[] UpgradeCertificate = [4, 5, 6];

    [TestMethod]
    public async Task ExecuteAsync_ImplicitTls_ReportsTheConnectsCertificates()
    {
        var connection = new ScriptedConnection(Bytes("* OK ready\r\n", "* CAPABILITY IMAP4rev1\r\nA001 OK done\r\n", "A002 OK LOGIN completed\r\n", ListReply, LogoutReply));
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null), peerCertificates: [LeafCertificate]));

        TransferResult result = await new ImapProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(Context(TransportSecurityLevel.None));

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.Report!.PeerCertificates.Count);
        CollectionAssert.AreEqual(LeafCertificate, result.Report.PeerCertificates[0].ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_STARTTLSUpgrade_ReportsTheUpgradesCertificatesNotTheCleartextConnects()
    {
        var plaintext = new ScriptedConnection(Bytes("* OK ready\r\n", "* CAPABILITY IMAP4rev1 STARTTLS\r\nA001 OK done\r\n", "A002 OK Begin TLS negotiation now\r\n"));
        var secured = new ScriptedConnection(Bytes("* CAPABILITY IMAP4rev1\r\nA003 OK done\r\n", "A004 OK LOGIN completed\r\n", "* LIST () \"/\" INBOX\r\nA005 OK LIST completed\r\n", "* BYE Logging out\r\nA006 OK LOGOUT completed\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(plaintext, new ConnectTimings(0, 0, 0, null)));
        var tls = new QueuedTlsProvider(ConnectResult.Connected(secured, null, peerCertificates: [UpgradeCertificate]));

        TransferResult result = await new ImapProtocolHandler(connector, tls).ExecuteAsync(Context(TransportSecurityLevel.Required));

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.Report!.PeerCertificates.Count);
        CollectionAssert.AreEqual(UpgradeCertificate, result.Report.PeerCertificates[0].ToArray());
    }

    private static TransferContext Context(TransportSecurityLevel level) =>
        new()
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18143/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("user", "secret"),
            SslLevel = level,
        };

    private static byte[][] Bytes(params string[] reads) => [.. reads.Select(Encoding.Latin1.GetBytes)];
}
