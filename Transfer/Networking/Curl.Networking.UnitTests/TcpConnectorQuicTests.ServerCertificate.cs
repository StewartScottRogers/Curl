using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// How a QUIC connect judges and words the server's certificate, measured with curl 8.24.0 on Windows (LibreSSL) and Linux
/// (OpenSSL) against a private root (BL-7129, ADR-1781).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    private const string NotOk = "SSL peer certificate or SSH remote key was not OK";

    [TestMethod]
    [DataRow(true, DisplayName = "Windows build")]
    [DataRow(false, DisplayName = "OpenSSL build")]
    public async Task ConnectMultiplexedAsync_WithCacertOfARootThatPublishesNoRevocation_Accepts(bool matchesSchannelBuild)
    {
        var (result, _) = await ConnectToPrivatelyIssuedAsync(matchesSchannelBuild, new PrivateServerCertificate());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
    }

    [TestMethod]
    [DataRow(true, true, CurlExitCode.PeerFailedVerification, DisplayName = "Windows build, revoked")]
    [DataRow(true, false, CurlExitCode.Ok, DisplayName = "Windows build, not revoked")]
    [DataRow(false, true, CurlExitCode.PeerFailedVerification, DisplayName = "OpenSSL build, revoked")]
    public async Task ConnectMultiplexedAsync_WithCacertAndCrlfile_RefusesTheCertificateTheListRevokes(bool matchesSchannelBuild, bool revoked, CurlExitCode expected)
    {
        var (result, _) = await ConnectToPrivatelyIssuedAsync(matchesSchannelBuild, new PrivateServerCertificate(), new TlsClientOptions(), listsRevocation: revoked);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        await using var connection = result.Connection;
    }

    [TestMethod]
    [DataRow(true, false, DisplayName = "Windows build, expired")]
    [DataRow(false, false, DisplayName = "OpenSSL build, expired")]
    [DataRow(true, true, DisplayName = "Windows build, unknown issuer")]
    [DataRow(false, true, DisplayName = "OpenSSL build, unknown issuer")]
    public async Task ConnectMultiplexedAsync_WhenTheChainIsRefused_GivesNoReasonAndNoHandshakeLines(bool matchesSchannelBuild, bool unknownIssuer)
    {
        var certificate = unknownIssuer ? new PrivateServerCertificate { IsIssuerListed = false } : new PrivateServerCertificate { DaysValid = -1 };

        var (result, events) = await ConnectToPrivatelyIssuedAsync(matchesSchannelBuild, certificate);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual($"Failed to connect to localhost:443 after 0 ms: {NotOk}", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "  Trying 127.0.0.1:443...", $"QUIC connect to 127.0.0.1 port 443 failed: {NotOk}", result.ErrorMessage },
            events.Info.TakeLast(3).ToArray());
        Assert.IsEmpty(events.Handshakes);
        AssertVerifyResult(events, 1);
    }

    [TestMethod]
    [DataRow(true, true, DisplayName = "Windows build, another DNS name")]
    [DataRow(false, true, DisplayName = "OpenSSL build, another DNS name")]
    [DataRow(true, false, DisplayName = "Windows build, a common name alone")]
    [DataRow(false, false, DisplayName = "OpenSSL build, a common name alone")]
    public async Task ConnectMultiplexedAsync_WhenTheNameDoesNotMatch_GivesTheReasonInTheVerboseLinesAlone(bool matchesSchannelBuild, bool hasDnsName)
    {
        var certificate = new PrivateServerCertificate { DnsName = hasDnsName ? "other.test" : null };

        var (result, events) = await ConnectToPrivatelyIssuedAsync(matchesSchannelBuild, certificate);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual($"Failed to connect to localhost:443 after 0 ms: {NotOk}", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "SSL: no alternative certificate subject name matches target hostname 'localhost'", $"QUIC connect to 127.0.0.1 port 443 failed: {NotOk}", result.ErrorMessage },
            events.Info.TakeLast(3).ToArray());
        var handshake = events.Handshakes.Single();
        Assert.IsTrue(handshake.Failed);
        Assert.IsTrue(handshake.HostNameMismatched);
        Assert.IsTrue(handshake.IsQuic);
        Assert.AreEqual("x25519", handshake.NegotiatedGroupName);
        Assert.HasCount(2, handshake.PeerCertificateChain);
        AssertVerifyResult(events, 1);
    }

    [TestMethod]
    [DataRow(true, false, 0, DisplayName = "Windows build")]
    [DataRow(false, false, 0, DisplayName = "OpenSSL build")]
    [DataRow(true, true, 20, DisplayName = "Windows build, -k")]
    [DataRow(false, true, 20, DisplayName = "OpenSSL build, -k")]
    public async Task ConnectMultiplexedAsync_WhenThePinnedKeyDiffers_GivesTheReasonInTheVerboseLinesAlone(bool matchesSchannelBuild, bool insecure, int verifyResult)
    {
        var options = new TlsClientOptions(Insecure: insecure, PinnedPublicKey: "sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=");

        var (result, events) = await ConnectToPrivatelyIssuedAsync(matchesSchannelBuild, new PrivateServerCertificate(), options);

        Assert.AreEqual(CurlExitCode.SslPinnedPubKeyNotMatch, result.ExitCode);
        Assert.AreEqual("Failed to connect to localhost:443 after 0 ms: SSL public key does not match pinned public key", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "SSL: public key does not match pinned public key", "QUIC connect to 127.0.0.1 port 443 failed: SSL public key does not match pinned public key", result.ErrorMessage },
            events.Info.TakeLast(3).ToArray());
        Assert.StartsWith("sha256//", events.Handshakes.Single().PinnedPublicKeyHash!);
        AssertVerifyResult(events, verifyResult);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "Windows build")]
    [DataRow(false, DisplayName = "OpenSSL build")]
    public async Task ConnectMultiplexedAsync_UnderInsecure_ReportsTheVerifyResult20(bool matchesSchannelBuild)
    {
        var (result, events) = await ConnectToPrivatelyIssuedAsync(matchesSchannelBuild, new PrivateServerCertificate(), new TlsClientOptions(Insecure: true));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
        AssertVerifyResult(events, 20);
    }

    private void AssertVerifyResult(RecordingTransferEvents events, long expected)
    {
        var reported = events.VerifyResults.Single();
        Diagnostics.Assert("verify result", expected, reported.VerifyResult);
        Assert.AreEqual(expected, reported.VerifyResult);
        Assert.IsFalse(reported.IsProxy);
    }

    /// <summary>What the server's certificate, signed by a private root, says.</summary>
    private sealed record PrivateServerCertificate
    {
        public string? DnsName { get; init; } = "localhost";

        public int DaysValid { get; init; } = 1;

        public bool IsIssuerListed { get; init; } = true;
    }

    // Connects to https://localhost/ with --cacert naming the root, or another root; listsRevocation adds a --crlfile that revokes the certificate or none.
    private async Task<(MultiplexedConnectResult Result, RecordingTransferEvents Events)> ConnectToPrivatelyIssuedAsync(
        bool matchesSchannelBuild,
        PrivateServerCertificate certificate,
        TlsClientOptions? options = null,
        bool? listsRevocation = null)
    {
        Diagnostics.Arrange("certificate", certificate);
        Diagnostics.Arrange("Schannel build", matchesSchannelBuild);
        using var rootKey = RSA.Create(2048);
        using var root = PrivateRoot("CN=private root", rootKey);
        using var otherKey = RSA.Create(2048);
        using var other = PrivateRoot("CN=other root", otherKey);
        using var serverKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var server = IssueServerCertificate(certificate, serverKey, root);
        options = (options ?? new TlsClientOptions()) with
        {
            CaCertificateFile = WriteFile("private-ca.pem", (certificate.IsIssuerListed ? root : other).ExportCertificatePem()),
            CertificateRevocationListFile = listsRevocation is { } revoked ? WriteFile("private-crl.pem", RevocationList(root, revoked ? server : null)) : null,
        };
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server(presentedCertificate: (server.RawData, serverKey)) };
        var events = new RecordingTransferEvents();

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild), LocalhostTarget(events));

        ActEvents(events);
        return (result, events);
    }

    private static X509Certificate2 PrivateRoot(string subject, RSA key)
    {
        var request = new X509CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-9), DateTimeOffset.UtcNow.AddDays(9));
    }

    private static X509Certificate2 IssueServerCertificate(PrivateServerCertificate certificate, ECDsa key, X509Certificate2 root)
    {
        var request = new X509CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        if (certificate.DnsName is { } dnsName)
        {
            var names = new SubjectAlternativeNameBuilder();
            names.AddDnsName(dnsName);
            request.CertificateExtensions.Add(names.Build());
        }

        using var rootKey = root.GetRSAPrivateKey()!;
        return request.Create(root.SubjectName, X509SignatureGenerator.CreateForRSA(rootKey, RSASignaturePadding.Pkcs1), DateTimeOffset.UtcNow.AddDays(-8), DateTimeOffset.UtcNow.AddDays(certificate.DaysValid), [7]);
    }

    private static string RevocationList(X509Certificate2 root, X509Certificate2? revoked)
    {
        var list = new CertificateRevocationListBuilder();
        if (revoked is not null)
        {
            list.AddEntry(revoked);
        }

        return PemEncoding.WriteString("X509 CRL", list.Build(root, System.Numerics.BigInteger.One, DateTimeOffset.UtcNow.AddDays(1), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }
}
