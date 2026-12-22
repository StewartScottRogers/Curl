using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// <see cref="HandBuiltTlsProvider" />'s half of STD-529 (ADR-1713), as
/// <see cref="SslStreamTlsProviderTests" /> pins it for the other provider.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    [DataRow(SchannelBuild, 0)]
    [DataRow(OpenSslBuild, 1)]
    public async Task AuthenticateAsClientAsync_WithARefusedPin_ListsTheCertificatesInTheOpenSslBuildAlone(bool matchesSchannelBuild, int listed)
    {
        var (result, _) = await HandshakeAsync(
            Provider(Tls12Only(new TlsClientOptions(Insecure: true, PinnedPublicKey: "sha256//AAAA")), matchesSchannelBuild), CertificateHost);

        Assert.AreEqual(CurlExitCode.SslPinnedPubKeyNotMatch, result.ExitCode);
        Assert.AreEqual(listed, result.PeerCertificates.Count);
    }
}
