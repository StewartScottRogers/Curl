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
/// STD-518 (BL-6974), measured with curl 8.24.0's OpenSSL build (OpenSSL 3.5.10 and 4.1.1) against
/// <c>openssl s_server -Verify 5 -CAfile root.pem</c>: the client's Certificate message holds the
/// <c>--cert</c> certificate and then every other certificate of its PEM file in file order, or of its
/// PKCS#12 file last one first, with and without <c>-k</c>. The port sent the first certificate alone.
/// </summary>
[TestClass]
public sealed class ClientCertificateChainTests
{
    private const string Passphrase = "secret";

    // Written by OpenSSL 3.5.9: openssl pkcs12 -export -in deep.crt -inkey deep.key -certfile cas.pem, where
    // cas.pem holds CN=int2, which issued CN=deep, and then CN=int, which issued CN=int2.
    private const string OpenSslPkcs12OfThreeCertificates = """
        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
        """;

    private static RSA s_clientKey = null!;

    private static X509Certificate2 s_root = null!;

    private static X509Certificate2 s_intermediate = null!;

    private static X509Certificate2 s_client = null!;

    private string _directory = null!;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [ClassInitialize]
    public static void CreateCertificates(TestContext context)
    {
        s_root = CertificateAuthority("CN=root", null);
        s_intermediate = CertificateAuthority("CN=int", s_root);
        s_clientKey = RSA.Create(2048);
        s_client = IssuedByTheIntermediate(new CertificateRequest("CN=client", s_clientKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [ClassCleanup]
    public static void DisposeCertificates()
    {
        s_client.Dispose();
        s_clientKey.Dispose();
        s_intermediate.Dispose();
        s_root.Dispose();
    }

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("curl-client-chain-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("PEM with --key")]
    [DataRow("PEM holding its key")]
    [DataRow("PEM with an encrypted key")]
    [DataRow("P12")]
    [DataRow("PEM blob")]
    [DataRow("P12 blob")]
    public void LoadAsOpenSslBuild_AFileHoldingTheIntermediate_KeepsTheCertificateAndThenTheIntermediate(string form)
    {
        Diagnostics.Arrange("form", form);

        AssertLoadedChain(OptionsFor(form), s_client, s_intermediate);
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_AnEcCertificateAndItsIntermediate_KeepsBoth()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var certificate = IssuedByTheIntermediate(new CertificateRequest("CN=ec", key, HashAlgorithmName.SHA256));

        AssertLoadedChain(PemOptions(key.ExportPkcs8PrivateKeyPem(), certificate, s_intermediate), certificate, s_intermediate);
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_APemFileOutOfChainOrder_KeepsTheOrderOfTheFile() =>
        AssertLoadedChain(
            PemOptions(s_clientKey.ExportPkcs8PrivateKeyPem(), s_client, s_root, s_intermediate),
            s_client,
            s_root,
            s_intermediate);

    [TestMethod]
    public void LoadAsOpenSslBuild_APkcs12FileOfThreeCertificates_KeepsTheOthersLastFirst()
    {
        var options = new TlsClientOptions(
            ClientCertificate: WriteFile("deep.p12", Convert.FromBase64String(OpenSslPkcs12OfThreeCertificates)),
            Passphrase: Passphrase,
            CertificateType: "P12");

        var (loaded, failure) = ClientCertificateLoader.LoadAsOpenSslBuild(options);

        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            string[] sent = [.. HandBuiltTlsProvider.ToTlsClientCertificate(loaded)!.CertificateChain.Select(SubjectOf)];
            Diagnostics.Assert("sent", "CN=deep CN=int CN=int2", string.Join(" ", sent));
            CollectionAssert.AreEqual(new[] { "CN=deep", "CN=int", "CN=int2" }, sent);
        }
    }

    private static string SubjectOf(byte[] der)
    {
        using var certificate = X509CertificateLoader.LoadCertificate(der);
        return certificate.Subject;
    }

    [TestMethod]
    public void LoadAsOpenSslBuild_ACertificateAlone_KeepsItAlone() =>
        AssertLoadedChain(PemOptions(s_clientKey.ExportPkcs8PrivateKeyPem(), s_client), s_client);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AuthenticateAsClientAsync_OverTls13_SendsTheIntermediateAfterTheCertificate(bool pkcs12)
    {
        using var pki = new OcspTestPki();
        var testServer = new Tls13TestServer(pki.LeafCredential) { RequestClientCertificate = true };
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(() => new Tls13RecordTestServer(server, testServer).HandshakeAsync());

        var result = await ConnectAsync(OptionsFor(pkcs12 ? "P12" : "PEM with --key") with { Insecure = true }, client);
        await serverTask;

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        AssertChain([s_client, s_intermediate], testServer.ClientCertificates);
        await result.Connection!.DisposeAsync();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AuthenticateAsClientAsync_OverTls12_SendsTheIntermediateAfterTheCertificate(bool pkcs12)
    {
        var (exitCode, received) = await Tls12HandshakeAsync(OptionsFor(pkcs12 ? "P12" : "PEM with --key"));

        Assert.AreEqual(CurlExitCode.Ok, exitCode);
        CollectionAssert.Contains(received, s_client.Thumbprint);
        CollectionAssert.Contains(received, s_intermediate.Thumbprint);
    }

    private async Task<(CurlExitCode ExitCode, string[] Received)> Tls12HandshakeAsync(TlsClientOptions options)
    {
        using var serverKey = RSA.Create(2048);
        using var ephemeral = new CertificateRequest("CN=localhost", serverKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var serverCertificate = X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pkcs12), null);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        string[] received = [];
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = serverCertificate,
                EnabledSslProtocols = SslProtocols.Tls12,
                ClientCertificateRequired = true,
                RemoteCertificateValidationCallback = (_, certificate, chain, _) =>
                {
                    received = [certificate!.GetCertHashString(), .. chain!.ChainPolicy.ExtraStore.Select(sent => sent.Thumbprint)];
                    return true;
                },
            });
        });

        var result = await ConnectAsync(options with { Insecure = true, MaximumVersion = TlsVersion.Tls12 }, client);
        await serverTask;
        Diagnostics.Act("received", string.Join(" ", received));
        await result.Connection!.DisposeAsync();
        return (result.ExitCode, received);
    }

    private static ValueTask<ConnectResult> ConnectAsync(TlsClientOptions options, Stream client) =>
        new HandBuiltTlsProvider(options, matchesSchannelBuild: false, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance)
            .AuthenticateAsClientAsync(new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);

    private void AssertLoadedChain(TlsClientOptions options, params X509Certificate2[] expected)
    {
        var (loaded, failure) = ClientCertificateLoader.LoadAsOpenSslBuild(options);

        Assert.IsNull(failure, failure?.ErrorMessage);
        using (loaded)
        {
            var presented = HandBuiltTlsProvider.ToTlsClientCertificate(loaded);
            Assert.IsNotNull(presented, "the certificate keeps its key");
            AssertChain(expected, presented.CertificateChain);
        }
    }

    private void AssertChain(X509Certificate2[] expected, IReadOnlyList<byte[]> actual)
    {
        string[] expectedSubjects = [.. expected.Select(certificate => certificate.Thumbprint)];
        string[] actualSubjects = [.. actual.Select(der => Convert.ToHexString(SHA1.HashData(der)))];
        Diagnostics.Assert("chain", string.Join(" ", expectedSubjects), string.Join(" ", actualSubjects));
        CollectionAssert.AreEqual(expectedSubjects, actualSubjects);
    }

    private TlsClientOptions OptionsFor(string form)
    {
        var chainPem = Pem(s_client, s_intermediate);
        var keyPem = s_clientKey.ExportPkcs8PrivateKeyPem();
        return form switch
        {
            "PEM with --key" => PemOptions(keyPem, s_client, s_intermediate),
            "PEM holding its key" => new TlsClientOptions(ClientCertificate: WriteFile("one.pem", Ascii(s_client.ExportCertificatePem() + "\n" + keyPem + "\n" + s_intermediate.ExportCertificatePem()))),
            "PEM with an encrypted key" => PemOptions(s_clientKey.ExportEncryptedPkcs8PrivateKeyPem(Passphrase, new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000)), s_client, s_intermediate) with { Passphrase = Passphrase },
            "P12" => new TlsClientOptions(ClientCertificate: WriteFile("chain.p12", Pkcs12Bytes()), Passphrase: Passphrase, CertificateType: "P12"),
            "PEM blob" => new TlsClientOptions(ClientCertificateBlob: new ReadOnlyMemory<byte>(Ascii(chainPem)), PrivateKeyBlob: new ReadOnlyMemory<byte>(Ascii(keyPem))),
            _ => new TlsClientOptions(ClientCertificateBlob: new ReadOnlyMemory<byte>(Pkcs12Bytes()), Passphrase: Passphrase, CertificateType: "P12"),
        };
    }

    private TlsClientOptions PemOptions(string keyPem, params X509Certificate2[] certificates) =>
        new(ClientCertificate: WriteFile("chain.pem", Ascii(Pem(certificates))), PrivateKey: WriteFile("client.key", Ascii(keyPem)));

    private static byte[] Pkcs12Bytes()
    {
        // The intermediate goes in without its key: of a file with two keys curl takes the first (ADR-1933).
        using var withKey = s_client.CopyWithPrivateKey(s_clientKey);
        using var intermediate = X509CertificateLoader.LoadCertificate(s_intermediate.RawData);
        return new X509Certificate2Collection { withKey, intermediate }.Export(X509ContentType.Pkcs12, Passphrase)!;
    }

    private static string Pem(params X509Certificate2[] certificates) => new X509Certificate2Collection(certificates).ExportCertificatePems();

    private static byte[] Ascii(string text) => System.Text.Encoding.ASCII.GetBytes(text);

    private string WriteFile(string name, byte[] contents)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllBytes(path, contents);
        return path;
    }

    private static X509Certificate2 CertificateAuthority(string subject, X509Certificate2? issuer)
    {
        // The key stays with the returned certificate, which signs the certificates under it.
        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(certificateAuthority: true, hasPathLengthConstraint: false, 0, critical: true));
        if (issuer is null)
        {
            return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(2));
        }

        using var certificate = request.Create(issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), [2]);
        return certificate.CopyWithPrivateKey(key);
    }

    private static X509Certificate2 IssuedByTheIntermediate(CertificateRequest request)
    {
        using var issuerKey = s_intermediate.GetECDsaPrivateKey()!;
        return request.Create(
            s_intermediate.SubjectName,
            X509SignatureGenerator.CreateForECDsa(issuerKey),
            DateTimeOffset.UtcNow.AddHours(-1),
            DateTimeOffset.UtcNow.AddHours(1),
            [3]);
    }
}
