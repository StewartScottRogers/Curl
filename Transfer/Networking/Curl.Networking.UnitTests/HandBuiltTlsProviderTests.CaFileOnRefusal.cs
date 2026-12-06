using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

// STD-284 (BL-6441): the hand-built client's failed handshake event names the --cacert file and
// its certificate count once the chain has been judged, so -v prints "added N certificate(s) from
// CA file" before the failure text, as curl's Schannel build does.
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithACacertThatDoesNotAnchorTheServerCertificate_ReportsTheFileOnTheFailedHandshake()
    {
        using var pki = new OcspTestPki();
        using var otherRoot = CreateUnrelatedRoot();
        var caFile = WriteFile("refused-ca.pem", otherRoot.ExportCertificatePem());
        var events = new RecordingTransferEvents();
        var testServer = new Tls13TestServer(pki.LeafCredential) { IssuerCertificates = [pki.Ca.RawData] };

        var (result, _) = await HandshakeWithTestServerAsync(
            Provider(new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true), SchannelBuild), testServer, events);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.AreEqual(caFile, handshake.CaCertificateFile);
        Assert.AreEqual(1, handshake.CaCertificateCount);
    }
}
