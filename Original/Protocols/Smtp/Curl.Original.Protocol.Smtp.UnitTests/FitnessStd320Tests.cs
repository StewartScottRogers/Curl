using System.Net;
using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins STD-320 for Smtp: the transfer's report carries the certificates its server presented, so
/// <c>%{num_certs}</c> and <c>%{certs}</c> are not empty over implicit TLS and after <c>STARTTLS</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd320Tests
{
    private static readonly byte[] LeafCertificate = [1, 2, 3];

    private static readonly byte[] UpgradeCertificate = [4, 5, 6];

    [TestMethod]
    public async Task ExecuteAsync_ImplicitTls_ReportsTheConnectsCertificates()
    {
        var connection = new ScriptedConnection(Bytes("220 localhost ESMTP\r\n", "250-localhost\r\n250 OK\r\n", SmtpRun.HelpReply, "221 Bye\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null), peerCertificates: [LeafCertificate]));

        TransferResult result = await new SmtpProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(Context(TransportSecurityLevel.None));

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.Report!.PeerCertificates.Count);
        CollectionAssert.AreEqual(LeafCertificate, result.Report.PeerCertificates[0].ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_STARTTLSUpgrade_ReportsTheUpgradesCertificatesNotTheCleartextConnects()
    {
        var plaintext = new ScriptedConnection(Bytes("220 localhost ESMTP\r\n", "250-localhost\r\n250 STARTTLS\r\n", "220 Ready to start TLS\r\n"));
        var secured = new ScriptedConnection(Bytes("250-localhost\r\n250 OK\r\n", SmtpRun.HelpReply, "221 Bye\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(plaintext, new ConnectTimings(0, 0, 0, null)));
        var tls = new QueuedTlsProvider(ConnectResult.Connected(secured, null, peerCertificates: [UpgradeCertificate]));

        TransferResult result = await new SmtpProtocolHandler(connector, tls).ExecuteAsync(Context(TransportSecurityLevel.Required));

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.Report!.PeerCertificates.Count);
        CollectionAssert.AreEqual(UpgradeCertificate, result.Report.PeerCertificates[0].ToArray());
    }

    private static TransferContext Context(TransportSecurityLevel level) =>
        new()
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18025/x"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("user", "secret"),
            SslLevel = level,
        };

    private static byte[][] Bytes(params string[] reads) => [.. reads.Select(Encoding.Latin1.GetBytes)];
}
