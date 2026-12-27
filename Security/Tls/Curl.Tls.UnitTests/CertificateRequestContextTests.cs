using static Curl.Tls.Tls13PipeDriver;

namespace Curl.Tls;

/// <summary>
/// A TLS 1.3 CertificateRequest's context is echoed whether RFC 8446 section 4.3.2 allows it there or not, as OpenSSL does
/// (BL-7415, ADR-1990): one that is not empty during the handshake, where the settings accept it, and an empty one after it. The test server checks the
/// context of the client's Certificate, and its Finished.
/// </summary>
[TestClass]
public sealed class CertificateRequestContextTests
{
    private static readonly byte[] Context = [1, 2];

    private static Tls13ClientSettings Offering(bool presentsCertificate)
    {
        TestServerCredential credential = TestServerCredential.Ed25519();
        return DefaultSettings with
        {
            ExtensionOrder = [.. Tls13ClientSettings.DefaultExtensionOrder, TlsExtensionType.PostHandshakeAuth],
            AcceptsCertificateRequestContextInHandshake = true,
            ClientCertificate = presentsCertificate ? new TlsClientCertificate([credential.Certificate], credential.SigningKey) : null,
        };
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ConnectAsync_RequestWithAContext_EchoesItAndConnects(bool presentsCertificate)
    {
        Tls13TestServer testServer = new(TestServerCredential.Ed25519()) { RequestClientCertificate = true, CertificateRequestContext = Context };

        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await ConnectAsync(testServer, Offering(presentsCertificate));

        await using Tls13ClientStream stream = client;
        await server.SendAsync(TlsContentType.ApplicationData, "after"u8.ToArray());
        CollectionAssert.AreEqual("after"u8.ToArray(), await ReadAsync(stream, 5));
        Assert.HasCount(presentsCertificate ? 1 : 0, testServer.ClientCertificates);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ReadAsync_RequestAfterTheHandshakeWithoutAContext_AnswersWithoutOne(bool presentsCertificate)
    {
        Tls13TestServer testServer = new(TestServerCredential.Ed25519());
        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await ConnectAsync(testServer, Offering(presentsCertificate));
        await using Tls13ClientStream stream = client;

        byte[] request = await server.SendCertificateRequestAsync([]);
        await server.SendAsync(TlsContentType.ApplicationData, "after"u8.ToArray());

        CollectionAssert.AreEqual("after"u8.ToArray(), await ReadAsync(stream, 5));
        await server.ReceiveCertificateRequestAnswerAsync(request, []);
        Assert.HasCount(presentsCertificate ? 1 : 0, testServer.ClientCertificates);
    }
}
