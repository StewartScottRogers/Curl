using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

// STD-410 (BL-6640): curl's Schannel build refuses an MD5-signed certificate in
// InitializeSecurityContext, before it loads the --cacert file, so the hand-built client's failed
// handshake event names no file and no count for it.
public sealed partial class HandBuiltTlsProviderTests
{
    private const string Md5WithRsaOid = "1.2.840.113549.1.1.4";

    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithACacertAndAnMd5SignedServerCertificate_ReportsNoFileOnTheFailedHandshake()
    {
        using var pki = new OcspTestPki();
        var caFile = WriteFile("md5-refused-ca.pem", pki.Ca.ExportCertificatePem());
        using var md5Leaf = Md5LabelledLeaf(pki);
        var credential = new TestServerCredential(md5Leaf.RawData, new EcdsaTlsSigningKey(pki.LeafKey), TlsSignatureScheme.EcdsaSecp256r1Sha256);
        var events = new RecordingTransferEvents();
        var testServer = new Tls13TestServer(credential) { IssuerCertificates = [pki.Ca.RawData] };

        var (result, _) = await HandshakeWithTestServerAsync(
            Provider(new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true), SchannelBuild), testServer, events);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode, result.ErrorMessage);
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.IsNull(handshake.CaCertificateFile);
        Assert.AreEqual(0, handshake.CaCertificateCount);
    }

    private static X509Certificate2 Md5LabelledLeaf(OcspTestPki pki)
    {
        var request = new CertificateRequest("CN=localhost", pki.LeafKey, HashAlgorithmName.SHA256);
        var generator = new Md5LabelledGenerator(pki.CaKey);
        var notBefore = DateTimeOffset.UtcNow.AddDays(-1);
        return request.Create(pki.Ca.SubjectName, generator, notBefore, notBefore.AddDays(30), new byte[] { 0x42 });
    }

    // Claims md5WithRSAEncryption and signs with the CA's ECDSA key: only the claim matters to the refusal.
    private sealed class Md5LabelledGenerator(ECDsa issuerKey) : X509SignatureGenerator
    {
        public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
        {
            var writer = new AsnWriter(AsnEncodingRules.DER);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(Md5WithRsaOid);
                writer.WriteNull();
            }

            return writer.Encode();
        }

        public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm) =>
            issuerKey.SignData(data, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);

        protected override PublicKey BuildPublicKey() => PublicKey.CreateFromSubjectPublicKeyInfo(issuerKey.ExportSubjectPublicKeyInfo(), out _);
    }
}
