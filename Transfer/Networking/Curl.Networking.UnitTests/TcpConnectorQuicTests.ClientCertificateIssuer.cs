using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// A lone <c>--cert</c> certificate over QUIC whose issuer <c>--cacert</c> lists, measured with curl 8.24.0 (BL-7118, ADR-1735).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow(false, 2, DisplayName = "OpenSSL build: with the issuer")]
    [DataRow(true, 1, DisplayName = "Windows build, whose QUIC runs on LibreSSL: alone")]
    public async Task ConnectMultiplexedAsync_WithACertWhoseIssuerIsInCacert_SendsWhatTheBuildSends(bool matchesSchannelBuild, int sent)
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server(requestClientCertificate: true) };
        var options = ClientCertificateIssuedBy(2048);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild), LocalhostTarget());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await using var connection = result.Connection!;
        var presented = opener.Opened.Single().Server!.Tls!.ClientCertificate!.CertificateList;
        Diagnostics.Assert("certificates sent", sent, presented.Count);
        Assert.HasCount(sent, presented);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithACertWhoseIssuerHasA1024BitKey_FailsWithExit60AndNoReason()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server(requestClientCertificate: true) };
        var events = new RecordingTransferEvents();
        var options = ClientCertificateIssuedBy(1024);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), LocalhostTarget(events));

        ActEvents(events);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual("Failed to connect to localhost:443 after 0 ms: SSL peer certificate or SSH remote key was not OK", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[]
            {
                "  Trying 127.0.0.1:443...",
                "QUIC connect to 127.0.0.1 port 443 failed: SSL peer certificate or SSH remote key was not OK",
                "Failed to connect to localhost:443 after 0 ms: SSL peer certificate or SSH remote key was not OK",
            },
            events.Info.TakeLast(3).ToArray());
    }

    private static ConnectTarget LocalhostTarget(ITransferEvents? events = null) =>
        new("localhost", 443, UseTls: true) { Events = events ?? NoTransferEvents.Instance, PoolScheme = "https" };

    // --cert with a certificate an RSA key of this size signed, and --cacert with that issuer and the server's certificate.
    private TlsClientOptions ClientCertificateIssuedBy(int issuerKeySize)
    {
        using var issuerKey = RSA.Create(issuerKeySize);
        using var issuer = new X509CertificateRequest("CN=client issuer", issuerKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var clientKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var client = new X509CertificateRequest("CN=client", clientKey, HashAlgorithmName.SHA256)
            .Create(issuer.SubjectName, X509SignatureGenerator.CreateForRSA(issuerKey, RSASignaturePadding.Pkcs1), DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1), [5]);
        Diagnostics.Arrange("issuer's key", $"RSA, {issuerKeySize} bits");
        return new TlsClientOptions(
            SkipRevocationCheck: true,
            CaCertificateFile: WriteFile("ca.pem", issuer.ExportCertificatePem() + "\n" + PemEncoding.WriteString("CERTIFICATE", QuicTestTlsServer.ServerCertificate)),
            ClientCertificate: WriteFile("client.pem", client.ExportCertificatePem() + "\n" + clientKey.ExportPkcs8PrivateKeyPem()));
    }
}
