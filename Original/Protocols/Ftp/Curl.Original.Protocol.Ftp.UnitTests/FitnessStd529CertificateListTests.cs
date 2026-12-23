using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins STD-529 for FTP over TLS: the report carries the certificates of a new control connection's
/// handshake, implicit or <c>AUTH</c>'s, and of a refused one, and none for a reused one, as curl
/// 8.24.0's <c>%{num_certs}</c> counts them.
/// </summary>
[TestClass]
public sealed class FitnessStd529CertificateListTests
{
    private const string Greeting = "220 Recorder ready\r\n";

    private const string LoggedIn = "331 Password required\r\n230 Logged in\r\n";

    private const string AfterLogin = "200 PBSZ=0\r\n200 Protection level set to P\r\n257 \"/\" is current directory\r\n200 NOOP ok\r\n221 Bye\r\n";

    private static readonly byte[] Certificate = [1, 2, 3];

    [TestMethod]
    public async Task ExecuteAsync_ImplicitTls_ReportsTheConnectsCertificates()
    {
        var control = ScriptedConnection.FromReplies(Greeting + LoggedIn + AfterLogin);
        var connect = ConnectResult.Connected(control, null, peerCertificates: [Certificate]);

        TransferResult result = await RunAsync("ftps://127.0.0.1/", connect);

        AssertCertificate(result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ImplicitTlsOnAReusedConnection_ReportsNoCertificates()
    {
        var control = ScriptedConnection.FromReplies(Greeting + LoggedIn + AfterLogin);
        var connect = ConnectResult.Connected(control, null, peerCertificates: [Certificate], isReused: true);

        TransferResult result = await RunAsync("ftps://127.0.0.1/", connect);

        Assert.AreEqual(0, result.Report!.PeerCertificates.Count);
    }

    [TestMethod]
    public async Task ExecuteAsync_AuthTls_ReportsTheUpgradesCertificates()
    {
        var control = ScriptedConnection.FromReplies(Greeting + "234 AUTH accepted\r\n");
        var secured = ScriptedConnection.FromReplies(LoggedIn + AfterLogin);

        TransferResult result = await RunAsync(
            "ftp://127.0.0.1/",
            ConnectResult.Connected(control),
            ConnectResult.Connected(secured, null, peerCertificates: [Certificate]));

        Assert.IsTrue(result.IsSuccess);
        AssertCertificate(result);
    }

    [TestMethod]
    public async Task ExecuteAsync_AuthTlsRefused_ReportsTheFailuresCertificates()
    {
        var control = ScriptedConnection.FromReplies(Greeting + "234 AUTH accepted\r\n");
        var refused = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "refused").WithPeerCertificates([Certificate]);

        TransferResult result = await RunAsync("ftp://127.0.0.1/", ConnectResult.Connected(control), refused);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        AssertCertificate(result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ImplicitTlsRefused_ReportsTheFailuresCertificates()
    {
        var refused = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "refused").WithPeerCertificates([Certificate]);

        TransferResult result = await RunAsync("ftps://127.0.0.1/", refused);

        AssertCertificate(result);
    }

    private static void AssertCertificate(TransferResult result)
    {
        Assert.AreEqual(1, result.Report!.PeerCertificates.Count);
        CollectionAssert.AreEqual(Certificate, result.Report.PeerCertificates[0].ToArray());
    }

    private static async Task<TransferResult> RunAsync(string url, ConnectResult connect, params ConnectResult[] handshakes)
    {
        var handler = new FtpProtocolHandler(new QueuedConnector(connect), new QueuedListener(), new QueuedTlsProvider(handshakes));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            NoBody = true,
            SslLevel = TransportSecurityLevel.Required,
            QuoteCommands = ["NOOP"],
        };

        return await handler.ExecuteAsync(context);
    }
}
