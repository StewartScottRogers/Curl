using System.Formats.Asn1;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Cryptography;
using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// The parameters of an <c>id-RSASSA-PSS</c> client key as the OpenSSL build obeys them, measured with curl 8.24.0 on
/// OpenSSL 3.5.10 and 4.1.1 against <c>openssl s_server -Verify 3</c>.
/// </summary>
[TestClass]
public sealed class RsaPssClientKeyTests
{
    private const string Sha256Oid = "2.16.840.1.101.3.4.2.1";

    private const string Mgf1Oid = "1.2.840.113549.1.1.8";

    private readonly string _directory = Directory.CreateTempSubdirectory("curl-pss-client-key-").FullName;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestCleanup]
    public void DeleteFiles() => Directory.Delete(_directory, recursive: true);

    // BL-7258: OpenSSL sends the Certificate and then cannot sign with TLS's salt, which is as long as the hash.
    [TestMethod]
    [DataRow(33)]
    [DataRow(64)]
    public async Task AuthenticateAsClientAsync_WithAKeyThatAsksForALongerSaltThanItsHash_FailsBeforeItSigns(int minimumSaltLength)
    {
        var (result, server) = await ConnectAsync(minimumSaltLength);

        Diagnostics.Assert("exit code", CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual("TLS connect error: error:1C8000AC:Provider routines::pss saltlen too small", result.ErrorMessage);
        Assert.HasCount(1, server.ClientCertificates, "the Certificate goes out before the key is asked to sign");
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(32)]
    public async Task AuthenticateAsClientAsync_WithAKeyThatAsksForNoLongerSaltThanItsHash_Signs(int minimumSaltLength)
    {
        var (result, server) = await ConnectAsync(minimumSaltLength);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);

        // The server has checked the CertificateVerify against the certificate's key.
        Assert.HasCount(1, server.ClientCertificates);
    }

    // BL-7307, measured with curl 8.24.0: the key loads, no TLS signature scheme uses its hash, and so no certificate is sent. A server
    // that asks for one then ends the connection: exit 35 with TLS 1.2 and 56 with TLS 1.3.
    [TestMethod]
    [DataRow("2.16.840.1.101.3.4.2.5")]
    [DataRow("2.16.840.1.101.3.4.2.6")]
    public async Task AuthenticateAsClientAsync_WithAKeyHeldToAHashTlsDoesNotSignWith_SendsNoCertificate(string hashOid)
    {
        var (result, server) = await ConnectAsync(minimumSaltLength: 20, hashOid);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsEmpty(server.ClientCertificates);
    }

    // BL-7264: OpenSSL signs with MGF1 over the hash the key names, whatever the hash of the signature.
    [TestMethod]
    [DataRow("1.3.14.3.2.26", "SHA1")]
    [DataRow("2.16.840.1.101.3.4.2.4", "SHA224")]
    [DataRow(Sha256Oid, "SHA256")]
    [DataRow("2.16.840.1.101.3.4.2.2", "SHA384")]
    [DataRow("2.16.840.1.101.3.4.2.3", "SHA512")]
    [DataRow("2.16.840.1.101.3.4.2.5", "SHA512/224")]
    [DataRow("2.16.840.1.101.3.4.2.6", "SHA512/256")]
    public void Read_AKeyThatNamesAHashForMgf1_SignsWithThatOne(string maskHashOid, string maskHash)
    {
        using var key = RSA.Create(2048);
        byte[] content = [1, 2, 3];

        var signingKey = HandBuiltPrivateKeyReader.Read(
            PrivateKeyInfo(key, 32, maskHashOid), HandBuiltPrivateKeyReader.RsaSsaPssOid, key.ExportRSAPublicKey());
        var signature = signingKey.Sign(TlsSignatureScheme.RsaPssPssSha256, content);

        var verified = RsaPssVerification.Verify(
            key.ExportParameters(includePrivateParameters: false), content, signature, HashAlgorithmName.SHA256, new HashAlgorithmName(maskHash), saltLength: 32);
        Diagnostics.Assert("verified with MGF1 over " + maskHash, true, verified);
        Assert.IsTrue(verified);
    }

    private async Task<(ConnectResult Result, Tls13TestServer Server)> ConnectAsync(int minimumSaltLength, string hashOid = Sha256Oid)
    {
        using var key = RSA.Create(2048);
        Diagnostics.Arrange("minimum salt length", minimumSaltLength);
        using var certificate = CertificateFor(key);
        var options = new TlsClientOptions(
            Insecure: true,
            ClientCertificate: WriteFile("cert.pem", certificate.ExportCertificatePem()),
            PrivateKey: WriteFile("key.pem", PemEncoding.WriteString("PRIVATE KEY", PrivateKeyInfo(key, minimumSaltLength, hashOid, hashOid))));
        using var pki = new OcspTestPki();
        var testServer = new Tls13TestServer(pki.LeafCredential) { RequestClientCertificate = true, ClientCertificateSchemes = [TlsSignatureScheme.RsaPssPssSha256] };
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(() => new Tls13RecordTestServer(server, testServer).HandshakeAsync());

        var result = await new HandBuiltTlsProvider(options, matchesSchannelBuild: false, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance)
            .AuthenticateAsClientAsync(new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);

        await ((Task)serverTask).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        Diagnostics.Act("result", $"{result.ExitCode} {result.ErrorMessage}");
        return (result, testServer);
    }

    private string WriteFile(string name, string contents)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, contents);
        return path;
    }

    private static X509Certificate2 CertificateFor(RSA key)
    {
        using var issuerKey = RSA.Create(2048);
        var subjectPublicKey = new PublicKey(new Oid(HandBuiltPrivateKeyReader.RsaSsaPssOid), null, new AsnEncodedData(key.ExportRSAPublicKey()));
        return new CertificateRequest(new X500DistinguishedName("CN=client"), subjectPublicKey, HashAlgorithmName.SHA256).Create(
            new X500DistinguishedName("CN=issuer"),
            X509SignatureGenerator.CreateForRSA(issuerKey, RSASignaturePadding.Pkcs1),
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1),
            [1]);
    }

    // The PKCS #8 of an id-RSASSA-PSS key held to a hash for the message, one for MGF1 and the least salt length.
    private static byte[] PrivateKeyInfo(RSA key, int minimumSaltLength, string maskHashOid, string hashOid = Sha256Oid)
    {
        AsnWriter writer = new(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteInteger(0);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(HandBuiltPrivateKeyReader.RsaSsaPssOid);
                WriteParameters(writer, minimumSaltLength, maskHashOid, hashOid);
            }

            writer.WriteOctetString(key.ExportRSAPrivateKey());
        }

        return writer.Encode();
    }

    private static void WriteParameters(AsnWriter writer, int minimumSaltLength, string maskHashOid, string hashOid)
    {
        using (writer.PushSequence())
        {
            using (writer.PushSequence(ExplicitField(0)))
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(hashOid);
            }

            using (writer.PushSequence(ExplicitField(1)))
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(Mgf1Oid);
                using (writer.PushSequence())
                {
                    writer.WriteObjectIdentifier(maskHashOid);
                }
            }

            using (writer.PushSequence(ExplicitField(2)))
            {
                writer.WriteInteger(minimumSaltLength);
            }
        }
    }

    private static Asn1Tag ExplicitField(int number) => new(TagClass.ContextSpecific, number, isConstructed: true);
}
