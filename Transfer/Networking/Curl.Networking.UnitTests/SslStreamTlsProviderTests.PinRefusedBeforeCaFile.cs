using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

// STD-342 (BL-6497): curl's Schannel build checks --pinnedpubkey before it loads the --cacert file,
// so a refused pin never prints "added N certificate(s) from CA file"; the failed handshake event
// names no file then.
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithACacertAndAnotherKeysHashPinned_ReportsNoFileOnTheFailedHandshake()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN=STD342 Root {Guid.NewGuid():N}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using var root = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-1), DateTimeOffset.UtcNow.AddYears(1));
        var caFile = Path.Combine(_caFileDirectory, "std342-root.pem");
        File.WriteAllText(caFile, root.ExportCertificatePem());
        var events = new RecordingTransferEvents();

        var result = await PinReportingHandshakeAsync(
            new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true, PinnedPublicKey: "sha256//AAAA"), events, SchannelBuild, ["http/1.1"]);

        Assert.AreEqual(CurlExitCode.SslPinnedPubKeyNotMatch, result.ExitCode, result.ErrorMessage);
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.IsNotNull(handshake.PinnedPublicKeyHash);
        Assert.IsNull(handshake.CaCertificateFile);
        Assert.AreEqual(0, handshake.CaCertificateCount);
    }
}
