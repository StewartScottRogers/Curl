using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The certificates a refused QUIC connect lists for <c>%{certs}</c> and <c>%{num_certs}</c>, measured with curl 8.24.0 <c>--http3-only</c>
/// on Windows (LibreSSL) and Linux (OpenSSL 4.1.1) against a server that sends its certificate and the issuer (BL-7102, ADR-1713).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow("another name", CurlExitCode.PeerFailedVerification, 2)]
    [DataRow("a wrong pin", CurlExitCode.SslPinnedPubKeyNotMatch, 2)]
    [DataRow("no staple", CurlExitCode.SslInvalidCertStatus, 2)]
    [DataRow("an untrusted chain", CurlExitCode.PeerFailedVerification, 0)]
    public async Task ConnectMultiplexedAsync_WhenTheCertificateIsRefused_ListsItOnlyOnceTheHandshakeIsOver(string refusal, CurlExitCode exitCode, int listed)
    {
        foreach (var matchesSchannelBuild in new[] { true, false })
        {
            using var pki = new OcspTestPki();
            using var otherPki = new OcspTestPki();
            var server = new QuicTestServer { PresentedCertificate = (pki.Leaf.RawData, pki.LeafKey), IssuerCertificates = [pki.Ca.RawData] };
            var opener = new QuicServerChannelOpener { ServerFor = _ => server };
            var trusted = refusal == "an untrusted chain" ? otherPki.Ca : pki.Ca;
            var options = new TlsClientOptions(
                CaCertificateFile: WriteFile("listed-ca.pem", trusted.ExportCertificatePem()),
                RequireCertificateStatus: refusal == "no staple",
                PinnedPublicKey: refusal == "a wrong pin" ? WrongPin : null);

            var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild), refusal == "another name" ? Target() : LocalhostTarget());

            Assert.AreEqual(exitCode, result.ExitCode, result.ErrorMessage);
            Assert.HasCount(listed, result.PeerCertificates);
            if (listed > 0)
            {
                CollectionAssert.AreEqual(pki.Leaf.RawData, result.PeerCertificates[0].ToArray());
            }
        }
    }
}
