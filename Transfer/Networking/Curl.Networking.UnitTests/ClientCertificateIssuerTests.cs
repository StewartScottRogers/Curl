using System.Net;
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
/// BL-7064, measured with curl 8.24.0 on OpenSSL 4.1.1 (ADR-1735): a <c>--cert</c> file of one certificate is sent with the
/// certificate that issued it when <c>--cacert</c> lists that one, and with nothing above it.
/// </summary>
[TestClass]
public sealed class ClientCertificateIssuerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    // Tests run in parallel and an RSA object is not safe to share, so each imports its own copy of the key.
    private static byte[] s_clientPkcs8 = null!;

    private readonly RSA _clientKey = RSA.Create();

    private static X509Certificate2 s_root = null!;

    private static X509Certificate2 s_intermediate = null!;

    private static X509Certificate2 s_client = null!;

    public TestContext TestContext { get; set; } = null!;

    [ClassInitialize]
    public static void CreateCertificates(TestContext context)
    {
        using var clientKey = RSA.Create(2048);
        s_clientPkcs8 = clientKey.ExportPkcs8PrivateKey();
        s_root = Authority("CN=root", null);
        s_intermediate = Authority("CN=int", s_root);
        s_client = Issue("CN=client", clientKey, s_intermediate);
    }

    [ClassCleanup]
    public static void DisposeCertificates()
    {
        s_client.Dispose();
        s_intermediate.Dispose();
        s_root.Dispose();
    }

    [TestInitialize]
    public void ImportClientKey() => _clientKey.ImportPkcs8PrivateKey(s_clientPkcs8, out _);

    [TestCleanup]
    public void DisposeClientKey() => _clientKey.Dispose();

    [TestMethod]
    public void Complete_AnchorsHoldingTheIssuerAndItsRoot_AddsTheIssuerAlone() =>
        AssertSent([s_client, s_intermediate], Presented(s_client), s_root, s_intermediate);

    [TestMethod]
    public void Complete_ACertificateTheRootIssued_AddsTheRoot() =>
        AssertSent([s_intermediate, s_root], Presented(s_intermediate), s_root);

    [TestMethod]
    public void Complete_AnchorsWithoutTheIssuer_AddsNothing() => AssertSent([s_client], Presented(s_client), s_root);

    [TestMethod]
    public void Complete_AChainOrASelfSignedCertificate_IsLeftAsItIs()
    {
        AssertSent([s_client, s_root], Presented(s_client, s_root), s_intermediate);
        AssertSent([s_root], Presented(s_root), s_root);
        Assert.IsNull(ClientCertificateIssuer.Complete(null, _ => [s_root], 2, Now));
    }

    [TestMethod]
    public void Complete_AnIssuersNameOverAnotherKey_AddsNothing()
    {
        using var impostor = Authority("CN=int", s_root);

        AssertSent([s_client], Presented(s_client), impostor);
    }

    [TestMethod]
    public void Complete_AnIssuerThatMayNotSignCertificates_IsAdded()
    {
        using var issuer = Authority("CN=limited", null, usage: X509KeyUsageFlags.DigitalSignature);
        using var client = Issue("CN=client", _clientKey, issuer);

        AssertSent([client, issuer], Presented(client), issuer);
    }

    [TestMethod]
    public void Complete_ACertificateWithoutKeyIdentifiers_GoesByTheName()
    {
        using var issuer = Authority("CN=plain", null, identified: false);
        using var client = Issue("CN=client", _clientKey, issuer, identified: false);
        using var identified = Issue("CN=client", _clientKey, issuer, authorityKeyIdentifier: [1, 2, 3]);

        AssertSent([client, issuer], Presented(client), issuer);
        AssertSent([identified, issuer], Presented(identified), issuer);
    }

    [TestMethod]
    public void Complete_SeveralCopiesOfTheIssuer_PrefersOneValidNowElseTheLastToExpire()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var older = Authority("CN=renewed", null, key: key, days: (-30, -20));
        using var old = Authority("CN=renewed", null, key: key, days: (-20, -10));
        using var current = Authority("CN=renewed", null, key: key, days: (-10, 10));
        using var future = Authority("CN=renewed", null, key: key, days: (5, 9));
        using var client = Issue("CN=client", _clientKey, current);

        AssertSent([client, current], Presented(client), future, old, current);
        AssertSent([client, old], Presented(client), older, old);
        AssertSent([client, future], Presented(client), old, future);
    }

    [TestMethod]
    [DataRow(2, true)]
    [DataRow(1, false)]
    [DataRow(0, false)]
    public void Complete_A1024BitIssuer_IsSentUpToLevelOneAndRefusedOnceTheServerAsksAboveIt(int securityLevel, bool refused)
    {
        using var key = RSA.Create(1024);
        var request = new CertificateRequest("CN=weak", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var weak = request.CreateSelfSigned(Now.AddDays(-1), Now.AddDays(1));
        using var client = new CertificateRequest("CN=client", _clientKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .Create(weak.SubjectName, X509SignatureGenerator.CreateForRSA(key, RSASignaturePadding.Pkcs1), Now.AddHours(-1), Now.AddHours(1), [4]);

        var completed = ClientCertificateIssuer.Complete(Presented(client), _ => [weak], securityLevel, Now)!;

        Assert.AreEqual(refused, completed.IsChainRefused);
        Assert.HasCount(2, completed.CertificateChain);
    }

    [TestMethod]
    [DataRow(false, false, 2, DisplayName = "OpenSSL build")]
    [DataRow(false, true, 1, DisplayName = "OpenSSL build with -k, which reads no --cacert")]
    [DataRow(true, false, 1, DisplayName = "Schannel build")]
    public async Task AuthenticateAsClientAsync_ASingleCertificateWhoseIssuerIsInCacert_SendsWhatTheBuildSends(bool matchesSchannelBuild, bool insecure, int sent)
    {
        var directory = Directory.CreateTempSubdirectory("curl-client-issuer-").FullName;
        try
        {
            using var pki = new OcspTestPki();
            using var withKey = s_client.CopyWithPrivateKey(_clientKey);
            var certificateFile = Path.Combine(directory, "client.p12");
            var caFile = Path.Combine(directory, "ca.pem");
            await File.WriteAllBytesAsync(certificateFile, withKey.Export(X509ContentType.Pkcs12, "x"));
            await File.WriteAllTextAsync(caFile, pki.Ca.ExportCertificatePem() + "\n" + s_intermediate.ExportCertificatePem() + "\n");
            var options = new TlsClientOptions(Insecure: insecure, SkipRevocationCheck: true, CaCertificateFile: caFile, ClientCertificate: certificateFile, CertificateType: "P12", Passphrase: "x");
            var testServer = new Tls13TestServer(pki.LeafCredential) { RequestClientCertificate = true };
            var (client, server) = InMemoryDuplexStream.CreatePair();
            var serverTask = Task.Run(() => new Tls13RecordTestServer(server, testServer).HandshakeAsync());

            var result = await new HandBuiltTlsProvider(options, matchesSchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance)
                .AuthenticateAsClientAsync(new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);
            await ((Task)serverTask).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

            TestDiagnostics.For(TestContext).Assert("certificates sent", sent, testServer.ClientCertificates.Count);
            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
            Assert.HasCount(sent, testServer.ClientCertificates);
            await result.Connection!.DisposeAsync();
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("bundle", "", 2, DisplayName = "built-in bundle")]
    [DataRow("bundle", "--capath", 2, DisplayName = "built-in bundle, with --capath")]
    [DataRow("bundle", "--cacert", 1, DisplayName = "built-in bundle, which --cacert replaces")]
    [DataRow("bundle", "--ca-native", 1, DisplayName = "built-in bundle, which the Windows stores stand in for")]
    [DataRow("directory", "", 2, DisplayName = "default directory")]
    [DataRow("directory", "--cacert", 2, DisplayName = "default directory, with --cacert")]
    [DataRow("directory", "--capath", 1, DisplayName = "default directory, which --capath replaces")]
    [DataRow("directory", "-k", 1, DisplayName = "default directory, under -k")]
    [DataRow("directory", "Schannel", 1, DisplayName = "default directory, Schannel build")]
    [DataRow("neither", "", 1, DisplayName = "no default store on this machine")]
    public void WithIssuer_AnIssuerOnlyTheDefaultTrustStoreLists_IsAddedWhereCurlLooksThere(string listedIn, string option, int sent)
    {
        // curl 8.24.0 on OpenSSL 4.1.1 with /etc/ssl/certs replaced in a mount namespace (BL-7118).
        var directory = Directory.CreateTempSubdirectory("curl-default-store-").FullName;
        try
        {
            var bundle = Path.Combine(directory, "bundle.crt");
            var hashed = Directory.CreateDirectory(Path.Combine(directory, "certs")).FullName;
            var otherRoot = Path.Combine(directory, "root.pem");
            File.WriteAllText(otherRoot, s_root.ExportCertificatePem());
            if (listedIn != "neither")
            {
                File.WriteAllText(listedIn == "bundle" ? bundle : Path.Combine(hashed, OpenSslSubjectNameHash.Of(s_intermediate.SubjectName) + ".0"), s_intermediate.ExportCertificatePem());
            }

            var options = new TlsClientOptions(
                Insecure: option == "-k",
                CaCertificateFile: option == "--cacert" ? otherRoot : null,
                CaCertificateDirectory: option == "--capath" ? Path.Combine(directory, "missing") : null);
            var verification = new ServerCertificateVerification(options, matchesSchannelBuild: option == "Schannel", TimeProvider.System)
            {
                ReadEnvironmentVariable = _ => null,
                DefaultCaBundleCandidates = [bundle],
                DefaultCaCertificateDirectory = hashed,
                TrustsOwnRootsBesideTheWindowsStores = option == "--ca-native",
            };
            var (chainPolicy, anchorsBesideSystemStore, _) = verification.ReadTrustAnchors();

            var completed = verification.WithIssuer(Presented(s_client), chainPolicy, anchorsBesideSystemStore, securityLevel: 2)!;

            TestDiagnostics.For(TestContext).Assert("certificates", sent, completed.CertificateChain.Count);
            CollectionAssert.AreEqual(
                new[] { s_client, s_intermediate }.Take(sent).Select(certificate => certificate.Thumbprint).ToArray(),
                completed.CertificateChain.Select(der => Convert.ToHexString(SHA1.HashData(der))).ToArray());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // BL-7724 (ADR-2057): a handler's own QUIC handshake sends the issuer --cacert holds, as --http3 does (ADR-1735).
    [TestMethod]
    [DataRow(false, 2, DisplayName = "OpenSSL build")]
    [DataRow(true, 1, DisplayName = "Schannel build")]
    public void TermsOfOwnQuicHandshake_ACertWhoseIssuerTheCaCertHolds_PresentsTheIssuerInTheOpenSslBuild(bool matchesSchannelBuild, int sent)
    {
        var directory = Directory.CreateTempSubdirectory("curl-own-quic-issuer-").FullName;
        try
        {
            var certificate = Path.Combine(directory, "client.pem");
            var authorities = Path.Combine(directory, "ca.pem");
            File.WriteAllText(certificate, s_client.ExportCertificatePem() + "\n" + _clientKey.ExportPkcs8PrivateKeyPem());
            File.WriteAllText(authorities, s_root.ExportCertificatePem() + "\n" + s_intermediate.ExportCertificatePem());
            var provider = new HandBuiltTlsProvider(new TlsClientOptions(CaCertificateFile: authorities, ClientCertificate: certificate), matchesSchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance);

            using var terms = provider.TermsOfOwnQuicHandshake();

            Assert.IsFalse(terms.IsRefused, terms.ErrorMessage);
            Assert.HasCount(sent, terms.ClientCertificateFor([])!.CertificateChain);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // BL-7738: a handler's own TLS 1.2 or DTLS 1.2 handshake sends the issuer too.
    [TestMethod]
    [DataRow(false, 2, DisplayName = "OpenSSL build")]
    [DataRow(true, 1, DisplayName = "Schannel build")]
    public void TermsOfOwnTls12Handshake_ACertWhoseIssuerTheCaCertHolds_PresentsTheIssuerInTheOpenSslBuild(bool matchesSchannelBuild, int sent)
    {
        var directory = Directory.CreateTempSubdirectory("curl-own-tls12-issuer-").FullName;
        try
        {
            using var withKey = s_client.CopyWithPrivateKey(_clientKey);
            var certificate = Path.Combine(directory, "client.p12");
            var authorities = Path.Combine(directory, "ca.pem");
            File.WriteAllBytes(certificate, withKey.Export(X509ContentType.Pkcs12, "x"));
            File.WriteAllText(authorities, s_root.ExportCertificatePem() + "\n" + s_intermediate.ExportCertificatePem());
            var options = new TlsClientOptions(CaCertificateFile: authorities, ClientCertificate: certificate, CertificateType: "P12", Passphrase: "x");
            var provider = new HandBuiltTlsProvider(options, matchesSchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance);

            using var terms = provider.TermsOfOwnTls12Handshake([0xC02F]);

            Assert.IsFalse(terms.IsRefused, terms.ErrorMessage);
            Assert.HasCount(sent, terms.ClientCertificateFor([])!.CertificateChain);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void WithIssuerFromItsAnchors_AnUnreadableCaCert_GivesTheCertificateAsLoaded()
    {
        var verification = new ServerCertificateVerification(new TlsClientOptions(CaCertificateFile: Path.Combine(Path.GetTempPath(), "curl-no-such-ca.pem")), matchesSchannelBuild: false, TimeProvider.System);
        var presented = Presented(s_client);

        Assert.AreSame(presented, verification.WithIssuerFromItsAnchors(presented, securityLevel: 2));
    }

    private void AssertSent(X509Certificate2[] expected, TlsClientCertificate presented, params X509Certificate2[] anchors)
    {
        var completed = ClientCertificateIssuer.Complete(presented, _ => anchors, 2, Now)!;

        string[] sent = [.. completed.CertificateChain.Select(Convert.ToHexString)];
        TestDiagnostics.For(TestContext).Assert("certificates", expected.Length, sent.Length);
        CollectionAssert.AreEqual(expected.Select(certificate => Convert.ToHexString(certificate.RawData)).ToArray(), sent);
        Assert.IsFalse(completed.IsChainRefused);
    }

    // The signing key plays no part here.
    private TlsClientCertificate Presented(params X509Certificate2[] chain) => new([.. chain.Select(certificate => certificate.RawData)], new RsaTlsSigningKey(_clientKey));

    private static X509Certificate2 Authority(string subject, X509Certificate2? issuer, ECDsa? key = null, bool identified = true, X509KeyUsageFlags? usage = null, (int From, int To)? days = null)
    {
        // The key stays with the returned certificate, which signs the certificates under it.
        key ??= ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        if (identified)
        {
            request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, critical: false));
        }

        if (usage is { } flags)
        {
            request.CertificateExtensions.Add(new X509KeyUsageExtension(flags, critical: true));
        }

        var (from, to) = days ?? (-100, 100);
        using var issuerKey = issuer?.GetECDsaPrivateKey();
        using var certificate = request.Create(issuer?.SubjectName ?? request.SubjectName, X509SignatureGenerator.CreateForECDsa(issuerKey ?? key), Now.AddDays(from), Now.AddDays(to), [2]);
        return certificate.CopyWithPrivateKey(key);
    }

    private static X509Certificate2 Issue(string subject, RSA key, X509Certificate2 issuer, bool identified = true, byte[]? authorityKeyIdentifier = null)
    {
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (authorityKeyIdentifier is not null)
        {
            request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromSubjectKeyIdentifier(authorityKeyIdentifier));
        }
        else if (identified)
        {
            request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(issuer, includeKeyIdentifier: true, includeIssuerAndSerial: false));
        }

        using var issuerKey = issuer.GetECDsaPrivateKey()!;
        return request.Create(issuer.SubjectName, X509SignatureGenerator.CreateForECDsa(issuerKey), Now.AddDays(-90), Now.AddDays(90), [3]);
    }
}
