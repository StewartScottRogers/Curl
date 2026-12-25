using System.Security.Cryptography;
using Curl.Cryptography;
using Curl.Testing;
using static Curl.Tls.Tls12PipeDriver;

namespace Curl.Tls;

/// <summary>
/// What the parameters of an <c>id-RSASSA-PSS</c> client key change (RFC 4055 section 3.3), as OpenSSL obeys them: a key that asks
/// for a longer salt than its hash is still chosen, its Certificate is sent, and the handshake then ends with
/// <c>internal_error</c> in place of a CertificateVerify (BL-7258, measured with curl 8.24.0).
/// </summary>
[TestClass]
public sealed class RsaPssKeyRestrictionTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("SHA256", TlsSignatureScheme.RsaPssPssSha256, 0, false)]
    [DataRow("SHA256", TlsSignatureScheme.RsaPssPssSha256, 32, false)]
    [DataRow("SHA256", TlsSignatureScheme.RsaPssPssSha256, 33, true)]
    [DataRow("SHA384", TlsSignatureScheme.RsaPssPssSha384, 48, false)]
    [DataRow("SHA384", TlsSignatureScheme.RsaPssPssSha384, 49, true)]
    [DataRow("SHA512", TlsSignatureScheme.RsaPssPssSha512, 64, false)]
    [DataRow("SHA512", TlsSignatureScheme.RsaPssPssSha512, 65, true)]
    public void AKeyRequiresALongerSaltWhenItsLeastIsLongerThanTheHash(string hash, int scheme, int minimumSaltLength, bool expected)
    {
        using RSA rsa = RSA.Create(2048);
        RsaTlsSigningKey key = new(rsa, certifiedAsPss: true, new RsaPssKeyRestriction(new HashAlgorithmName(hash), new HashAlgorithmName(hash), minimumSaltLength));

        bool requiresLongerSalt = key.RequiresLongerSaltThan(TlsSignatureScheme.FindRule((ushort)scheme)!);

        Diagnostics.Assert("requires a longer salt", expected, requiresLongerSalt);
        Assert.AreEqual(expected, requiresLongerSalt);
        Assert.IsTrue(key.CanSign((ushort)scheme), "the scheme is chosen whatever the salt");
    }

    [TestMethod]
    public void AKeyWithoutParametersAndAKeyOfAnotherTypeRequireNoLongerSalt()
    {
        using RSA rsa = RSA.Create(2048);

        Assert.IsFalse(new RsaTlsSigningKey(rsa, certifiedAsPss: true).RequiresLongerSaltThan(TlsSignatureScheme.FindRule(TlsSignatureScheme.RsaPssPssSha256)!));
        Assert.IsFalse(new Ed25519TlsSigningKey(new byte[32]).RequiresLongerSaltThan(TlsSignatureScheme.FindRule(TlsSignatureScheme.Ed25519)!));
    }

    // BL-7264: the salt is as long as the signature's hash, and MGF1 uses the hash the key names.
    [TestMethod]
    [DataRow("SHA256", TlsSignatureScheme.RsaPssPssSha256, "SHA1", 32)]
    [DataRow("SHA384", TlsSignatureScheme.RsaPssPssSha384, "SHA224", 48)]
    [DataRow("SHA512", TlsSignatureScheme.RsaPssPssSha512, "SHA256", 64)]
    [DataRow("SHA256", TlsSignatureScheme.RsaPssPssSha256, "SHA256", 32)]
    public void AKeySignsWithMgf1OverTheHashItNames(string hash, int scheme, string maskHash, int saltLength)
    {
        using RSA rsa = RSA.Create(2048);
        RsaTlsSigningKey key = new(rsa, certifiedAsPss: true, new RsaPssKeyRestriction(new HashAlgorithmName(hash), new HashAlgorithmName(maskHash), 20));
        byte[] content = [1, 2, 3];

        byte[] signature = key.Sign((ushort)scheme, content);

        RSAParameters publicKey = rsa.ExportParameters(includePrivateParameters: false);
        bool verified = RsaPssVerification.Verify(publicKey, content, signature, new HashAlgorithmName(hash), new HashAlgorithmName(maskHash), saltLength);
        Diagnostics.Assert("verified", true, verified);
        Assert.IsTrue(verified);
        Assert.AreEqual(hash == maskHash, rsa.VerifyData(content, signature, new HashAlgorithmName(hash), RSASignaturePadding.Pss));
    }

    [TestMethod]
    public async Task OnTlsOneTwoTheCertificateAndKeyExchangeGoOutBeforeTheAlert()
    {
        TestServerCredential credential = CredentialAskingForALongerSalt();
        Tls12TestServer testServer = new(TestServerCredential.Ed25519())
        {
            RequestClientCertificate = true,
            ClientCertificateSchemes = [TlsSignatureScheme.RsaPssPssSha256],
        };
        (Task<Tls12ConnectResult> pending, Tls12RecordTestServer server, _) =
            Start(testServer, DefaultSettings with
            {
                SignatureAlgorithms = [TlsSignatureScheme.Ed25519, TlsSignatureScheme.RsaPssPssSha256],
                ClientCertificate = new TlsClientCertificate([credential.Certificate], credential.SigningKey),
            });
        await server.SendFlightAsync(await server.AnswerClientHelloAsync());

        // Read before the result, which a client that signed would never give: it would wait for the server's Finished.
        byte[] certificate = (await server.ReceiveAsync())!.Bytes;
        Assert.AreEqual(HandshakeType.Certificate, (HandshakeType)certificate[0]);
        Assert.IsGreaterThan(credential.Certificate.Length, certificate.Length, "the certificate itself, not an empty list");
        Assert.AreEqual(HandshakeType.ClientKeyExchange, (HandshakeType)(await server.ReceiveAsync())!.Bytes[0]);
        Assert.AreEqual(TlsAlertDescription.InternalError, await ReceiveFatalAlertAsync(server));
        Assert.IsTrue((await pending).Failure!.ClientKeyRequiresLongerSalt);
    }

    [TestMethod]
    public void OnTlsOneThreeTheCertificateGoesOutBeforeTheAlert()
    {
        TestServerCredential credential = CredentialAskingForALongerSalt();
        Tls13TestServer server = new(TestServerCredential.Ed25519()) { RequestClientCertificate = true, ClientCertificateSchemes = [TlsSignatureScheme.RsaPssPssSha256] };
        using Tls13ClientHandshake client = new(
            new Tls13ClientSettings { ServerName = "localhost", ClientCertificate = new TlsClientCertificate([credential.Certificate], credential.SigningKey) },
            SystemTlsRandomSource.Instance,
            new RecordingCertificateVerifier());

        Tls13HandshakeOutput output = HandshakeDriver.Run(client, server);

        Assert.AreEqual(TlsAlertDescription.InternalError, output.Failure!.Alert);
        Assert.IsTrue(output.Failure.ClientKeyRequiresLongerSalt);
        Assert.AreEqual((byte)HandshakeType.Certificate, Assert.ContainsSingle(output.BytesToSend).Bytes[0]);
        Assert.IsTrue(client.ClientCertificateSent);
        Assert.IsFalse(output.IsComplete);
    }

    private static TestServerCredential CredentialAskingForALongerSalt() =>
        TestServerCredential.RsaPss(TlsSignatureScheme.RsaPssPssSha256, new RsaPssKeyRestriction(HashAlgorithmName.SHA256, HashAlgorithmName.SHA256, 33));
}
