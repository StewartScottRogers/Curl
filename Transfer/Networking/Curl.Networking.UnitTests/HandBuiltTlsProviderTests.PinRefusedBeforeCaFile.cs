using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

// STD-342 (BL-6497): curl's Schannel build checks --pinnedpubkey before it loads the --cacert file,
// so the hand-built client's failed handshake event names no file for a refused pin.
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithACacertAndAnotherKeysHashPinned_ReportsNoFileOnTheFailedHandshake()
    {
        using var pki = new OcspTestPki();
        var caFile = WriteFile("pin-refused-ca.pem", pki.Ca.ExportCertificatePem());
        var events = new RecordingTransferEvents();
        var testServer = new Tls13TestServer(pki.LeafCredential) { IssuerCertificates = [pki.Ca.RawData] };

        var (result, _) = await HandshakeWithTestServerAsync(
            Provider(new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true, PinnedPublicKey: "sha256//AAAA"), SchannelBuild), testServer, events);

        Assert.AreEqual(CurlExitCode.SslPinnedPubKeyNotMatch, result.ExitCode, result.ErrorMessage);
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.IsNotNull(handshake.PinnedPublicKeyHash);
        Assert.IsNull(handshake.CaCertificateFile);
        Assert.AreEqual(0, handshake.CaCertificateCount);
    }
}
