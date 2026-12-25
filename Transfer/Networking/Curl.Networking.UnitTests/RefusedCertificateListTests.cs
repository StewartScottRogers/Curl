using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins STD-529's rule for a failed handshake's <c>%{certs}</c> (ADR-1713): curl 8.24.0's OpenSSL
/// build lists them for a refusal made after the handshake and for no other failure.
/// </summary>
[TestClass]
public sealed class RefusedCertificateListTests
{
    private static readonly ReadOnlyMemory<byte>[] Certificates = [new byte[] { 1 }];

    [TestMethod]
    [DataRow(CurlExitCode.PeerFailedVerification, "SSL: no alternative certificate subject name matches target hostname 'a'", 1)]
    [DataRow(CurlExitCode.SslPinnedPubKeyNotMatch, "SSL: public key does not match pinned public key", 1)]
    [DataRow(CurlExitCode.SslInvalidCertStatus, "No OCSP response received", 1)]
    [DataRow(CurlExitCode.PeerFailedVerification, "SSL certificate problem: unable to get local issuer certificate", 0)]
    [DataRow(CurlExitCode.SslConnectError, "TLS connect error", 0)]
    public void ListingCertificatesRefusedAfterHandshake_ListsThemOnlyForARefusalAfterTheHandshake(CurlExitCode exitCode, string message, int listed)
    {
        var failed = ConnectResult.Failed(exitCode, message);

        ConnectResult result = ServerCertificateVerification.ListingCertificatesRefusedAfterHandshake(failed, Certificates);

        Assert.AreEqual(listed, result.PeerCertificates.Count);
    }

    [TestMethod]
    public void NumberedConnectFailure_KeepsThePeerCertificates()
    {
        var failed = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "refused").WithPeerCertificates(Certificates);

        ConnectResult numbered = NumberedConnectFailure.Of(failed, 3);

        Assert.AreEqual(1, numbered.PeerCertificates.Count);
    }
}
