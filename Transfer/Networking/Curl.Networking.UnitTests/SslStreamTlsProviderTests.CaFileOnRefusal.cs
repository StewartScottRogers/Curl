using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

// STD-284 (BL-6441): curl's Schannel build loads the --cacert file just before it judges the
// server's chain, so a refused chain still follows "added N certificate(s) from CA file" in -v;
// the failed handshake event names the file and its certificate count.
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithACacertThatDoesNotAnchorTheServerCertificate_ReportsTheFileOnTheFailedHandshake()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN=STD284 Unrelated Root {Guid.NewGuid():N}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var unrelatedRoot = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-1), DateTimeOffset.UtcNow.AddYears(1));
        var caFile = Path.Combine(_caFileDirectory, "unrelated-root.pem");
        File.WriteAllText(caFile, unrelatedRoot.ExportCertificatePem());
        var events = new RecordingTransferEvents();

        var result = await PinReportingHandshakeAsync(new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true), events, SchannelBuild, ["http/1.1"]);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.AreEqual(caFile, handshake.CaCertificateFile);
        Assert.AreEqual(1, handshake.CaCertificateCount);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithoutACacertAndAnUntrustedCertificate_ReportsNoFileOnTheFailedHandshake()
    {
        var events = new RecordingTransferEvents();

        var result = await PinReportingHandshakeAsync(new TlsClientOptions(), events, SchannelBuild, ["http/1.1"]);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsNull(handshake.CaCertificateFile);
        Assert.AreEqual(0, handshake.CaCertificateCount);
    }
}
