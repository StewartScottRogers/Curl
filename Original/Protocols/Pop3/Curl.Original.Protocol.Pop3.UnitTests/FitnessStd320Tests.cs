using System.Net;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins STD-320 for Pop3: the transfer's report carries the certificates its server presented, so
/// <c>%{num_certs}</c> and <c>%{certs}</c> are not empty over implicit TLS and after <c>STLS</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd320Tests
{
    private static readonly byte[] LeafCertificate = [1, 2, 3];

    private static readonly byte[] UpgradeCertificate = [4, 5, 6];

    [TestMethod]
    public async Task ExecuteAsync_ImplicitTls_ReportsTheConnectsCertificates()
    {
        var connection = new ScriptedConnection(Bytes("+OK hi\r\n", "+OK Capability list follows\r\nUSER\r\n.\r\n", "+OK\r\n", "+OK logged in\r\n", "+OK 2 messages\r\n1 52\r\n.\r\n", "+OK Bye\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null), peerCertificates: [LeafCertificate]));

        TransferResult result = await new Pop3ProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(Context(TransportSecurityLevel.None));

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.Report!.PeerCertificates.Count);
        CollectionAssert.AreEqual(LeafCertificate, result.Report.PeerCertificates[0].ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_STLSUpgrade_ReportsTheUpgradesCertificatesNotTheCleartextConnects()
    {
        var plaintext = new ScriptedConnection(Bytes("+OK hi\r\n", "+OK Capability list follows\r\nUSER\r\nSTLS\r\n.\r\n", "+OK go\r\n"));
        var secured = new ScriptedConnection(Bytes("+OK Capability list follows\r\nUSER\r\n.\r\n", "+OK\r\n", "+OK logged in\r\n", "+OK 2 messages\r\n1 52\r\n.\r\n", "+OK Bye\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(plaintext, new ConnectTimings(0, 0, 0, null)));
        var tls = new QueuedTlsProvider(ConnectResult.Connected(secured, null, peerCertificates: [UpgradeCertificate]));

        TransferResult result = await new Pop3ProtocolHandler(connector, tls).ExecuteAsync(Context(TransportSecurityLevel.Required));

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.Report!.PeerCertificates.Count);
        CollectionAssert.AreEqual(UpgradeCertificate, result.Report.PeerCertificates[0].ToArray());
    }

    private static TransferContext Context(TransportSecurityLevel level) =>
        new()
        {
            Url = CurlUrl.Parse("pop3://127.0.0.1:18110/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("user", "secret"),
            SslLevel = level,
        };

    private static byte[][] Bytes(params string[] reads) => [.. reads.Select(Encoding.Latin1.GetBytes)];
}
