using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Tls;
using CertificateRequest = Curl.Tls.CertificateRequest;
using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Quic;

/// <summary>
/// A server's CertificateRequest after the handshake: each curl 8.24.0 build keeps the connection, the LibreSSL one unanswered,
/// the OpenSSL one answering with its certificate (measured, ADR-2066).
/// </summary>
[TestClass]
public sealed class QuicPostHandshakeCertificateRequestTests
{
    private static readonly byte[] Request = new CertificateRequest([1, 2, 3, 4], [SignatureAlgorithmsExtension.Encode([TlsSignatureScheme.EcdsaSecp256r1Sha256])]).Encode();

    [TestMethod]
    public void LibreSslSettings_ACertificateRequestAfterTheHandshake_IsPassedOver()
    {
        ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        EcdsaTlsSigningKey signingKey = new(key);
        key.Dispose();
        Tls13ClientSettings tls = QuicClientSettings.CreateLibreSslTlsSettings("localhost") with
        {
            ClientCertificate = new TlsClientCertificate([[1]], signingKey),
        };

        (QuicTestServer server, QuicClientConnectionState client) = Connect(tls);
        using (server)
        using (client)
        {
            Assert.IsNull(client.Failure);
            Assert.AreEqual(0, client.Tls.PostHandshakeCertificateRequestCount);
            Assert.AreEqual(0, CryptoAnswered(server));
        }
    }

    // QuicDialer disposes the --cert certificate once connected; the signing key taken from it still signs.
    [TestMethod]
    public void OpenSslSettings_ACertificateRequestAfterTheCertificateIsDisposed_IsAnsweredWithIt()
    {
        Tls13ClientSettings tls = QuicClientSettings.CreateOpenSslTlsSettings("localhost") with { ClientCertificate = CertificateThenDisposed() };

        (QuicTestServer server, QuicClientConnectionState client) = Connect(tls);
        using (server)
        using (client)
        {
            Assert.IsNull(client.Failure);
            Assert.AreEqual(1, client.Tls.PostHandshakeCertificateRequestCount);
            Assert.IsTrue(client.Tls.ClientCertificateSent);
            Assert.IsGreaterThan(0, CryptoAnswered(server));
        }
    }

    private static TlsClientCertificate CertificateThenDisposed()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 certificate = new X509CertificateRequest("CN=client", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return new TlsClientCertificate([certificate.RawData], new EcdsaTlsSigningKey(certificate.GetECDsaPrivateKey()!));
    }

    private static (QuicTestServer Server, QuicClientConnectionState Client) Connect(Tls13ClientSettings tls)
    {
        QuicTestServer server = new() { FramesAfterHandshake = _ => [new QuicHandshakeDoneFrame(), new QuicCryptoFrame(0, Request)] };
        // X25519 alone: the test server answers no other key share.
        QuicClientConnectionState client = QuicClientConnectionStateTest.Client(new QuicClientSettings
        {
            Tls = tls with { SupportedGroups = [TlsNamedGroup.X25519], KeyShareGroups = [TlsNamedGroup.X25519] },
        });
        for (IReadOnlyList<byte[]> datagrams = client.Start(); datagrams.Count > 0;)
        {
            datagrams = [.. datagrams.SelectMany(server.Receive).ToList().SelectMany(datagram => client.Receive(datagram))];
        }

        return (server, client);
    }

    private static int CryptoAnswered(QuicTestServer server) =>
        server.ClientPackets.Where(packet => packet.Type == QuicPacketType.OneRtt).SelectMany(packet => packet.Frames).OfType<QuicCryptoFrame>().Sum(frame => frame.Data.Length);
}
