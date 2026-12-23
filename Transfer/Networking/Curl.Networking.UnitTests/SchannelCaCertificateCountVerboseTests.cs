using System.Text;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

// STD-284 (BL-6395): with a --cacert file and revocation checking on, curl's Schannel build runs on
// the hand-built client, whose handshake event must still name the file and the certificates it
// added, so -v prints "added N certificate(s) from CA file" and, for each TLS 1.3 ticket, the
// "reusing certificate store from cache" line of the renegotiation.
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithACacertAndRevocationChecking_ReportsTheFileAndItsCertificateCount()
    {
        using var pki = new OcspTestPki();
        var caFile = WriteFile("count-ca.pem", pki.Ca.ExportCertificatePem());
        var events = new RecordingTransferEvents();
        var testServer = new Tls13TestServer(pki.LeafCredential) { IssuerCertificates = [pki.Ca.RawData] };

        var (result, _) = await HandshakeWithTestServerAsync(
            Provider(new TlsClientOptions(CaCertificateFile: caFile, RevocationCheckBestEffort: true), SchannelBuild), testServer, events);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(caFile, events.Handshakes[0].CaCertificateFile);
        Assert.AreEqual(1, events.Handshakes[0].CaCertificateCount);
        await result.Connection!.DisposeAsync();
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithoutACacert_ReportsNoFileAndNoCertificates()
    {
        using var pki = new OcspTestPki();
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithTestServerAsync(
            Provider(new TlsClientOptions(Insecure: true), SchannelBuild), new Tls13TestServer(pki.LeafCredential), events);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsNull(events.Handshakes[0].CaCertificateFile);
        Assert.AreEqual(0, events.Handshakes[0].CaCertificateCount);
        await result.Connection!.DisposeAsync();
    }

    [TestMethod]
    public void CaCertificateCount_SystemStoreWithoutARevocationCheck_IsZero()
    {
        // --ssl-no-revoke without --cacert: the Schannel build judges with no chain policy of its own.
        var verification = new ServerCertificateVerification(new TlsClientOptions(SkipRevocationCheck: true), SchannelBuild, TimeProvider.System);

        var verifier = new HandBuiltCertificateVerifier(verification, null, [], null, "localhost");

        Assert.AreEqual(0, verifier.CaCertificateCount);
    }

    [TestMethod]
    public async Task ReadAsync_SchannelWithACacertAfterATicketRecord_ReportsTheTicketNamingTheHandshakeItRenegotiates()
    {
        using var pki = new OcspTestPki();
        var caFile = WriteFile("ticket-ca.pem", pki.Ca.ExportCertificatePem());
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var records = new Tls13RecordTestServer(serverStream, new Tls13TestServer(pki.LeafCredential) { IssuerCertificates = [pki.Ca.RawData] });
        var serverTask = Task.Run(async () =>
        {
            await records.HandshakeAsync();
            await records.SendAsync(Curl.Tls.TlsContentType.Handshake, new NewSessionTicket(7200, 0, [1], [9, 9, 1], []).Encode());
            await records.SendAsync(Curl.Tls.TlsContentType.ApplicationData, Encoding.ASCII.GetBytes("hello"));
        });
        var events = new RecordingTransferEvents();

        var result = await Provider(new TlsClientOptions(CaCertificateFile: caFile, RevocationCheckBestEffort: true), SchannelBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;
        _ = await result.Connection!.ReadAsync(new byte[5], CancellationToken.None);
        await result.Connection.DisposeAsync();

        var ticket = events.TlsMessages.Single(message => !message.Sent && message.Bytes.Span[0] == 4);
        Assert.AreSame(events.Handshakes[0], ticket.RenegotiatedHandshake);
    }
}
