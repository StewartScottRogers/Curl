using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// BL-7074, measured with curl 8.24.0 on OpenSSL 4.1.1 (ADR-1734): a <c>--cert</c> certificate whose key is below the
/// security level is exit 58 before any handshake, with the text of its <c>--cert-type</c>; a SHA-1 signature is accepted;
/// <c>@SECLEVEL=</c> in <c>--ciphers</c> moves the level.
/// </summary>
[TestClass]
public sealed class ClientCertificateSecurityLevelTests
{
    private const string LeafError = "error:0A00018F:SSL routines::ee key too small";

    private const string IssuerError = "error:0A00018D:SSL routines::ca key too small";

    private const string Reasons = "(no key found, wrong passphrase, or wrong file format?)";

    // Tests run in parallel and an RSA object is not safe to share, so each imports its own copy of the keys.
    private static byte[] s_weakPkcs8 = null!;

    private static byte[] s_pkcs8 = null!;

    private readonly RSA _weakKey = RSA.Create();

    private readonly RSA _key = RSA.Create();

    private string _directory = null!;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [ClassInitialize]
    public static void CreateKeys(TestContext context)
    {
        using var weakKey = RSA.Create(1024);
        using var key = RSA.Create(2048);
        s_weakPkcs8 = weakKey.ExportPkcs8PrivateKey();
        s_pkcs8 = key.ExportPkcs8PrivateKey();
    }

    [TestInitialize]
    public void ImportKeysAndCreateDirectory()
    {
        _weakKey.ImportPkcs8PrivateKey(s_weakPkcs8, out _);
        _key.ImportPkcs8PrivateKey(s_pkcs8, out _);
        _directory = Directory.CreateTempSubdirectory("curl-client-level-").FullName;
    }

    [TestCleanup]
    public void DisposeKeysAndDeleteDirectory()
    {
        _weakKey.Dispose();
        _key.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    [TestMethod]
    [DataRow("PEM", false)]
    [DataRow("DER", false)]
    [DataRow("P12", false)]
    [DataRow("PEM", true)]
    [DataRow("DER", true)]
    [DataRow("P12", true)]
    public void Load_A1024BitCertificateInTheOpenSslBuild_FailsWithExit58AndCurlsText(string type, bool asBlob)
    {
        using var certificate = SelfSigned(_weakKey, HashAlgorithmName.SHA256);
        var options = OptionsFor(certificate, _weakKey, type, asBlob);
        var name = asBlob ? "(memory blob)" : options.ClientCertificate;

        var (loaded, failure) = Load(options);

        AssertFailed(loaded, failure, type switch
        {
            "PEM" => $"could not load PEM client certificate from {name}, OpenSSL error {LeafError}, {Reasons}",
            "DER" => $"could not load ASN1 client certificate from {name}, OpenSSL error {LeafError}, {Reasons}",
            _ => $"could not load PKCS12 client certificate, OpenSSL error {LeafError}",
        });
    }

    [TestMethod]
    [DataRow("PEM", "DEFAULT@SECLEVEL=0")]
    [DataRow("DER", "DEFAULT@SECLEVEL=0")]
    [DataRow("P12", "DEFAULT@SECLEVEL=1")]
    public void Load_A1024BitSha1CertificateAtALowerSecurityLevel_Loads(string type, string ciphers)
    {
        using var certificate = SelfSigned(_weakKey, HashAlgorithmName.SHA1);

        AssertLoaded(Load(OptionsFor(certificate, _weakKey, type, asBlob: false) with { Ciphers = ciphers }));
    }

    [TestMethod]
    public void Load_ASha1CertificateAtTheDefaultLevel_Loads()
    {
        using var certificate = SelfSigned(_key, HashAlgorithmName.SHA1);

        AssertLoaded(Load(OptionsFor(certificate, _key, "PEM", asBlob: false)));
    }

    [TestMethod]
    public void Load_A2048BitCertificateAtLevel3_FailsWithExit58()
    {
        using var certificate = SelfSigned(_key, HashAlgorithmName.SHA256);

        var (loaded, failure) = Load(OptionsFor(certificate, _key, "P12", asBlob: false) with { Ciphers = "DEFAULT@SECLEVEL=3" });

        AssertFailed(loaded, failure, $"could not load PKCS12 client certificate, OpenSSL error {LeafError}");
    }

    [TestMethod]
    public void Load_AWeakCertificateWhoseKeyFileIsMissing_ReportsTheWeakKeyFirst()
    {
        using var certificate = SelfSigned(_weakKey, HashAlgorithmName.SHA256);
        var options = OptionsFor(certificate, _weakKey, "PEM", asBlob: false) with { PrivateKey = Path.Combine(_directory, "missing.key") };

        var (loaded, failure) = Load(options);

        AssertFailed(loaded, failure, $"could not load PEM client certificate from {options.ClientCertificate}, OpenSSL error {LeafError}, {Reasons}");
    }

    [TestMethod]
    public void Load_APemFileWhoseSecondCertificateIsWeak_FailsWithExit58NamingACaKey()
    {
        using var certificate = SelfSigned(_key, HashAlgorithmName.SHA256);
        using var weak = SelfSigned(_weakKey, HashAlgorithmName.SHA256);
        var options = OptionsFor(certificate, _key, "PEM", asBlob: false);
        File.AppendAllText(options.ClientCertificate!, "\n" + weak.ExportCertificatePem());

        var (loaded, failure) = Load(options);

        AssertFailed(loaded, failure, $"could not load PEM client certificate from {options.ClientCertificate}, OpenSSL error {IssuerError}, {Reasons}");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Load_AWeakBlobInTheSchannelBuild_IsNotJudgedByOpenSslsLevel(bool asPkcs12)
    {
        using var certificate = SelfSigned(_weakKey, HashAlgorithmName.SHA256);

        AssertLoaded(ClientCertificateLoader.Load(OptionsFor(certificate, _weakKey, asPkcs12 ? "P12" : "PEM", asBlob: true), matchesSchannelBuild: true, new FakeClientCertificateStore()));
    }

    [TestMethod]
    [DataRow(TlsVersion.Tls12)]
    [DataRow(TlsVersion.Tls13)]
    public async Task AuthenticateAsClientAsync_APkcs12FileWithAWeakIssuerTheServerAsksFor_FailsWithExit35(TlsVersion version)
    {
        using var certificate = SelfSigned(_key, HashAlgorithmName.SHA256);
        using var weak = SelfSigned(_weakKey, HashAlgorithmName.SHA256);
        var options = OptionsFor(certificate, _key, "P12", asBlob: false, weak);

        var (asked, alert) = await ConnectAsync(options, version, requestsCertificate: true);

        Diagnostics.Assert("error", $"TLS connect error: {IssuerError}", asked.ErrorMessage);
        Assert.AreEqual(CurlExitCode.SslConnectError, asked.ExitCode);
        Assert.AreEqual($"TLS connect error: {IssuerError}", asked.ErrorMessage);
        Assert.IsTrue(alert, "the server's handshake ended too");
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_APkcs12FileWithAWeakIssuerTheServerDoesNotAskFor_Connects()
    {
        using var certificate = SelfSigned(_key, HashAlgorithmName.SHA256);
        using var weak = SelfSigned(_weakKey, HashAlgorithmName.SHA256);

        var (connected, _) = await ConnectAsync(OptionsFor(certificate, _key, "P12", asBlob: false, weak), TlsVersion.Tls13, requestsCertificate: false);

        Assert.AreEqual(CurlExitCode.Ok, connected.ExitCode, connected.ErrorMessage);
        await connected.Connection!.DisposeAsync();
    }

    // The client's result, and whether the server's side of the handshake failed. The server is the hand-built TLS 1.3
    // one or SslStream for TLS 1.2, so the test needs no TLS 1.3 from the platform.
    private static async Task<(ConnectResult Result, bool ServerFailed)> ConnectAsync(TlsClientOptions options, TlsVersion version, bool requestsCertificate)
    {
        using var pki = new OcspTestPki();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            if (version == TlsVersion.Tls13)
            {
                await new Tls13RecordTestServer(server, new Tls13TestServer(pki.LeafCredential) { RequestClientCertificate = requestsCertificate }).HandshakeAsync();
                return;
            }

            using var serverKey = RSA.Create(2048);
            using var ephemeral = SelfSigned(serverKey, HashAlgorithmName.SHA256);
            using var withKey = ephemeral.CopyWithPrivateKey(serverKey);
            using var serverCertificate = X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pkcs12), null);
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = serverCertificate,
                EnabledSslProtocols = SslProtocols.Tls12,
                ClientCertificateRequired = requestsCertificate,
                RemoteCertificateValidationCallback = (_, _, _, _) => true,
            });
        });

        var result = await new HandBuiltTlsProvider(options with { Insecure = true, MaximumVersion = version }, matchesSchannelBuild: false, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance)
            .AuthenticateAsClientAsync(new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);
        await ((Task)serverTask).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return (result, serverTask.IsFaulted);
    }

    private static (X509Certificate2? Certificate, ConnectResult? Failure) Load(TlsClientOptions options) =>
        ClientCertificateLoader.Load(options, matchesSchannelBuild: false, new FakeClientCertificateStore());

    private void AssertFailed(X509Certificate2? loaded, ConnectResult? failure, string message)
    {
        Diagnostics.Assert("error", message, failure?.ErrorMessage);
        Assert.IsNull(loaded);
        Assert.IsNotNull(failure);
        Assert.AreEqual(CurlExitCode.SslCertProblem, failure.ExitCode);
        Assert.AreEqual(message, failure.ErrorMessage);
    }

    private static void AssertLoaded((X509Certificate2? Certificate, ConnectResult? Failure) result)
    {
        using var certificate = result.Certificate;
        Assert.IsNull(result.Failure, result.Failure?.ErrorMessage);
        Assert.IsTrue(certificate!.HasPrivateKey);
    }

    private TlsClientOptions OptionsFor(X509Certificate2 certificate, RSA key, string type, bool asBlob, params X509Certificate2[] others)
    {
        byte[] contents = type switch
        {
            "PEM" => System.Text.Encoding.ASCII.GetBytes(certificate.ExportCertificatePem()),
            "DER" => certificate.RawData,
            _ => Pkcs12(certificate, key, others),
        };
        byte[] keyPem = System.Text.Encoding.ASCII.GetBytes(key.ExportPkcs8PrivateKeyPem());
        return asBlob
            ? new TlsClientOptions(ClientCertificateBlob: contents, PrivateKeyBlob: keyPem, CertificateType: type, Passphrase: "x")
            : new TlsClientOptions(ClientCertificate: WriteFile("client." + type, contents), PrivateKey: WriteFile("client.key", keyPem), CertificateType: type, Passphrase: "x");
    }

    private static byte[] Pkcs12(X509Certificate2 certificate, RSA key, X509Certificate2[] others)
    {
        using var withKey = certificate.CopyWithPrivateKey(key);
        var contents = new X509Certificate2Collection(withKey);
        contents.AddRange(others);
        return contents.Export(X509ContentType.Pkcs12, "x")!;
    }

    private string WriteFile(string name, byte[] contents)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllBytes(path, contents);
        return path;
    }

    // The certificate alone, without its key.
    private static X509Certificate2 SelfSigned(RSA key, HashAlgorithmName hash)
    {
        var request = new CertificateRequest("CN=client", key, hash, RSASignaturePadding.Pkcs1);
        return request.Create(request.SubjectName, new RsaGenerator(key), DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), [7]);
    }

    // Signs with SHA-1 too, which .NET's own generator refuses.
    private sealed class RsaGenerator(RSA key) : X509SignatureGenerator
    {
        public override byte[] GetSignatureAlgorithmIdentifier(HashAlgorithmName hashAlgorithm)
        {
            var writer = new System.Formats.Asn1.AsnWriter(System.Formats.Asn1.AsnEncodingRules.DER);
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(hashAlgorithm == HashAlgorithmName.SHA1 ? "1.2.840.113549.1.1.5" : "1.2.840.113549.1.1.11");
                writer.WriteNull();
            }

            return writer.Encode();
        }

        public override byte[] SignData(byte[] data, HashAlgorithmName hashAlgorithm) => key.SignData(data, hashAlgorithm, RSASignaturePadding.Pkcs1);

        protected override PublicKey BuildPublicKey() => PublicKey.CreateFromSubjectPublicKeyInfo(key.ExportSubjectPublicKeyInfo(), out _);
    }
}
