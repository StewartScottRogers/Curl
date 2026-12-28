using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// <c>--ca-native</c> beside <c>--cacert</c> and <c>--capath</c> over QUIC, measured with curl 8.24.0 <c>--http3-only</c> on Windows
/// (LibreSSL): the Windows stores and the roots given are both trusted (BL-7146, ADR-1867).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow("--cacert", true)]
    [DataRow("--capath", true)]
    [DataRow("--cacert <other> --capath", true)]
    [DataRow("--cacert <other>", false)]
    [DataRow("--capath <other>", false)]
    public async Task ConnectMultiplexedAsync_WithCaNativeOnTheWindowsBuild_TrustsTheRootsGivenAndNamesTheWindowsStores(string trust, bool accepted)
    {
        using var pki = new OcspTestPki();
        // Two roots of one name in the two places are another case, which curl refuses (SameNamedRootsTests).
        using var otherPki = new OcspTestPki("CN=Other Test CA");
        var file = trust.StartsWith("--cacert", StringComparison.Ordinal)
            ? WriteFile($"native-ca-{Guid.NewGuid():N}.pem", (trust == "--cacert" ? pki : otherPki).Ca.ExportCertificatePem())
            : null;
        var directory = trust.Contains("--capath", StringComparison.Ordinal)
            ? HashedDirectoryOf((trust == "--capath <other>" ? otherPki : pki).Ca)
            : null;
        var options = new TlsClientOptions(CaCertificateFile: file, CaCertificateDirectory: directory) { UsesNativeCaStore = true };

        var (result, events) = await ConnectTrustingAsync(pki, options, matchesSchannelBuild: true);

        Assert.AreEqual(accepted ? CurlExitCode.Ok : CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
        await (result.Connection?.DisposeAsync() ?? ValueTask.CompletedTask);
        var described = (TlsTrustEvent)events.TlsEvents[0];
        Assert.IsTrue(described.UsesWindowsSystemStores);
        Assert.AreEqual(file, described.CaCertificateFile);
        Assert.AreEqual(directory, described.CaCertificateDirectory);
        Assert.IsFalse(described.UnusableCaCertificatesIgnored);
    }

    // "error setting certificate verify locations, continuing anyway": the directory is not loaded either.
    [TestMethod]
    [DataRow("no certificate", false)]
    [DataRow("no certificate", true)]
    [DataRow("no such file", true)]
    public async Task ConnectMultiplexedAsync_WithCaNativeAndAnUnusableCaFileOnTheWindowsBuild_TrustsTheWindowsStoresAlone(string fault, bool withTheRootInADirectory)
    {
        using var pki = new OcspTestPki();
        var file = fault == "no certificate" ? WriteFile($"unusable-ca-{Guid.NewGuid():N}.pem", "nothing here") : Path.Combine(_certificateDirectory, "no-such-file.pem");
        var options = new TlsClientOptions(CaCertificateFile: file, CaCertificateDirectory: withTheRootInADirectory ? HashedDirectoryOf(pki.Ca) : null) { UsesNativeCaStore = true };

        var (result, events) = await ConnectTrustingAsync(pki, options, matchesSchannelBuild: true);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
        var trust = (TlsTrustEvent)events.TlsEvents[0];
        Assert.IsTrue(trust.UnusableCaCertificatesIgnored);
        Assert.IsTrue(trust.UsesWindowsSystemStores);
        Assert.IsFalse(trust.TrustAnchorsFailedToLoad);
        Assert.AreEqual(file, trust.CaCertificateFile);
    }

    // A list file that holds no list is read, and refused, without any root given too (measured: 82, and 0 with -k, ADR-1897).
    [TestMethod]
    [DataRow(false, false, CurlExitCode.SslCrlBadfile)]
    [DataRow(true, false, CurlExitCode.SslCrlBadfile)]
    [DataRow(false, true, CurlExitCode.Ok)]
    public async Task ConnectMultiplexedAsync_WithARevocationListFileAloneOnTheWindowsBuild_ReadsItBesideTheWindowsStores(bool native, bool insecure, CurlExitCode expected)
    {
        using var pki = new OcspTestPki();
        var file = WriteFile($"no-list-{Guid.NewGuid():N}.pem", "nothing here");
        var options = new TlsClientOptions(Insecure: insecure, CertificateRevocationListFile: file) { UsesNativeCaStore = native };

        var (result, events) = await ConnectTrustingAsync(pki, options, matchesSchannelBuild: true);

        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        await (result.Connection?.DisposeAsync() ?? ValueTask.CompletedTask);
        Assert.IsTrue(((TlsTrustEvent)events.TlsEvents[0]).UsesWindowsSystemStores);
    }

    // curl refuses a server the Windows stores trust when no list is its CA's, or when that list names it (ADR-1867, ADR-1897).
    [TestMethod]
    [DataRow("another CA's", CurlExitCode.PeerFailedVerification)]
    [DataRow("its CA's, naming it", CurlExitCode.PeerFailedVerification)]
    [DataRow("its CA's, empty", CurlExitCode.Ok)]
    public void Judge_AChainTheWindowsStoresTrustWithARevocationListAlone_IsHeldToTheList(string list, CurlExitCode expected)
    {
        using var root = CreateNativeStoreCertificate("CN=native root", null, out var rootKey);
        using var leaf = CreateNativeStoreCertificate("CN=localhost", (root, rootKey), out _);
        using var otherRoot = CreateNativeStoreCertificate("CN=other root", null, out _);
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.CustomTrustStore.Add(root);
        Assert.IsTrue(chain.Build(leaf));
        var builder = new CertificateRevocationListBuilder();
        if (list == "its CA's, naming it")
        {
            builder.AddEntry(leaf);
        }

        var der = builder.Build(list == "another CA's" ? otherRoot : root, System.Numerics.BigInteger.One, DateTimeOffset.UtcNow.AddDays(5), HashAlgorithmName.SHA256);
        var file = WriteFile($"native-{Guid.NewGuid():N}.crl", PemEncoding.WriteString("X509 CRL", der));
        var verification = BesideTheWindowsStores(new TlsClientOptions(CertificateRevocationListFile: file));
        var (chainPolicy, anchorsBesideSystemStore, revocationLists) = verification.ReadTrustAnchors();

        var (_, failure) = verification.Judge(SslPolicyErrors.None, chain, "localhost", anchorsBesideSystemStore, revocationLists, [leaf.RawData]);

        Assert.AreEqual(X509ChainTrustMode.System, chainPolicy!.TrustMode);
        Assert.IsEmpty(anchorsBesideSystemStore);
        Assert.AreEqual(expected, failure?.ExitCode ?? CurlExitCode.Ok);
    }

    // Only the Windows build has the stores --ca-native names; -k reads none, and a blob beside it was not measured.
    [TestMethod]
    [DataRow("OpenSSL build")]
    [DataRow("-k")]
    [DataRow("blob")]
    public async Task ConnectMultiplexedAsync_WithCaNativeWhereItAddsNothing_TrustsWhatItDid(string where)
    {
        using var pki = new OcspTestPki();
        var pem = pki.Ca.ExportCertificatePem();
        var options = new TlsClientOptions(
            Insecure: where == "-k",
            CaCertificateFile: where == "blob" ? null : WriteFile($"native-elsewhere-{Guid.NewGuid():N}.pem", pem),
            CaCertificateBlob: where == "blob" ? System.Text.Encoding.ASCII.GetBytes(pem) : (ReadOnlyMemory<byte>?)null)
        {
            UsesNativeCaStore = true,
        };

        var (result, events) = await ConnectTrustingAsync(pki, options, matchesSchannelBuild: where != "OpenSSL build");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
        Assert.IsFalse(((TlsTrustEvent)events.TlsEvents[0]).UsesWindowsSystemStores);
    }

    // The Windows stores keep the online revocation check they have without the roots given (ADR-1781).
    [TestMethod]
    [DataRow(false, X509RevocationMode.Online)]
    [DataRow(true, X509RevocationMode.NoCheck)]
    public void ReadTrustAnchors_BesideTheWindowsStores_KeepsTheSystemStoreAndItsRevocationCheck(bool skipsRevocationCheck, X509RevocationMode expected)
    {
        using var pki = new OcspTestPki();
        using var otherPki = new OcspTestPki("CN=Other Test OCSP CA");
        var verification = BesideTheWindowsStores(new TlsClientOptions(
            CaCertificateFile: WriteFile($"beside-{Guid.NewGuid():N}.pem", pki.Ca.ExportCertificatePem()),
            CaCertificateDirectory: HashedDirectoryOf(otherPki.Ca),
            SkipRevocationCheck: skipsRevocationCheck));

        var (chainPolicy, anchorsBesideSystemStore, _) = verification.ReadTrustAnchors();

        Assert.AreEqual(X509ChainTrustMode.System, chainPolicy!.TrustMode);
        Assert.AreEqual(expected, chainPolicy.RevocationMode);
        Assert.IsTrue(chainPolicy.DisableCertificateDownloads);
        CollectionAssert.AreEquivalent(
            new[] { pki.Ca.Thumbprint, otherPki.Ca.Thumbprint },
            anchorsBesideSystemStore.Select(certificate => certificate.Thumbprint).ToArray());
        Assert.IsNull(verification.DefaultCaBundleFile);
    }

    // A chain built without fault stands for one the Windows stores trust; its intermediate, which the server did not send,
    // stands for one of the CA store, which curl's build reads too.
    [TestMethod]
    public void Judge_AChainTheWindowsStoresTrust_IsAcceptedBesideTheRootsGiven()
    {
        using var pki = new OcspTestPki();
        using var root = CreateNativeStoreCertificate("CN=native root", null, out var rootKey);
        using var intermediate = CreateNativeStoreCertificate("CN=native intermediate", (root, rootKey), out var intermediateKey);
        using var leaf = CreateNativeStoreCertificate("CN=localhost", (intermediate, intermediateKey), out _);
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.CustomTrustStore.Add(root);
        chain.ChainPolicy.ExtraStore.Add(intermediate);
        Assert.IsTrue(chain.Build(leaf));

        var (observed, failure) = BesideTheWindowsStores(new TlsClientOptions(CaCertificateFile: "unread.pem"))
            .Judge(SslPolicyErrors.None, chain, "localhost", [pki.Ca], null, [leaf.RawData]);

        Assert.IsNull(failure);
        Assert.AreEqual(OpenSslVerifyResult.Ok, observed.VerifyResult);
    }

    // No revocation answer for a chain the roots given do not anchor: refused, unless --ssl-revoke-best-effort.
    [TestMethod]
    [DataRow(false, CurlExitCode.PeerFailedVerification)]
    [DataRow(true, CurlExitCode.Ok)]
    public void Judge_AnUnknownRevocationStatusBesideTheWindowsStores_IsToleratedByBestEffortOnly(bool bestEffort, CurlExitCode expected)
    {
        using var pki = new OcspTestPki();
        using var root = CreateNativeStoreCertificate("CN=native root", null, out var rootKey);
        using var leaf = CreateNativeStoreCertificate("CN=localhost", (root, rootKey), out _);
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
        chain.ChainPolicy.CustomTrustStore.Add(root);
        Assert.IsFalse(chain.Build(leaf));

        var (_, failure) = BesideTheWindowsStores(new TlsClientOptions(CaCertificateFile: "unread.pem", RevocationCheckBestEffort: bestEffort))
            .Judge(SslPolicyErrors.RemoteCertificateChainErrors, chain, "localhost", [pki.Ca], null, [leaf.RawData]);

        Assert.AreEqual(expected, failure?.ExitCode ?? CurlExitCode.Ok);
    }

    // curl leaves a certificate of the Windows stores out when its key usage does not include signing certificates, as the .NET
    // development certificate's does not, and takes any that --cacert names (measured with curl 8.24.0, ADR-2022).
    [TestMethod]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, "Windows stores", CurlExitCode.PeerFailedVerification)]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, "Windows stores, --ca-native", CurlExitCode.PeerFailedVerification)]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, "--cacert, --ca-native", CurlExitCode.Ok)]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, "Windows stores, over TCP", CurlExitCode.Ok)]
    [DataRow(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyCertSign, "Windows stores", CurlExitCode.Ok)]
    [DataRow(X509KeyUsageFlags.None, "Windows stores", CurlExitCode.Ok)]
    [DataRow(X509KeyUsageFlags.None, "Windows stores, --ca-native", CurlExitCode.Ok)]
    public void Judge_ASelfSignedServerCertificateTheWindowsStoresTrust_IsTrustedOnlyWhenCurlImportsIt(X509KeyUsageFlags usage, string trust, CurlExitCode expected)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        if (usage != X509KeyUsageFlags.None)
        {
            request.CertificateExtensions.Add(new X509KeyUsageExtension(usage, true));
        }

        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.CustomTrustStore.Add(certificate);
        Assert.IsTrue(chain.Build(certificate));
        var verification = trust.EndsWith("--ca-native", StringComparison.Ordinal)
            ? BesideTheWindowsStores(new TlsClientOptions { UsesNativeCaStore = true })
            : new ServerCertificateVerification(new TlsClientOptions(), matchesSchannelBuild: true, TimeProvider.System) { IsOverQuic = !trust.EndsWith("TCP", StringComparison.Ordinal) };

        var (observed, failure) = verification.Judge(SslPolicyErrors.None, chain, "localhost", trust.StartsWith("--cacert", StringComparison.Ordinal) ? [certificate] : [], null, [certificate.RawData]);

        Assert.AreEqual(expected, failure?.ExitCode ?? CurlExitCode.Ok);
        Assert.AreEqual(expected == CurlExitCode.Ok ? OpenSslVerifyResult.Ok : OpenSslVerifyResult.Unspecified, observed.VerifyResult);
    }

    private static ServerCertificateVerification BesideTheWindowsStores(TlsClientOptions options) =>
        new(options, matchesSchannelBuild: false, TimeProvider.System)
        {
            TrustsOwnRootsBesideTheWindowsStores = true,
            DefaultCaCertificateDirectory = null,
            IsOverQuic = true,
            ReadEnvironmentVariable = name => name == "CURL_CA_BUNDLE" ? "unread.pem" : null,
        };

    private static X509Certificate2 CreateNativeStoreCertificate(string subject, (X509Certificate2 Certificate, ECDsa Key)? issuer, out ECDsa key)
    {
        key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(subject != "CN=localhost", false, 0, true));
        if (issuer is not { } signer)
        {
            return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
        }


        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        return request.Create(
            signer.Certificate.SubjectName,
            X509SignatureGenerator.CreateForECDsa(signer.Key),
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(20),
            RandomNumberGenerator.GetBytes(8));
    }
}
