using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What the OpenSSL build trusts when <c>--capath</c> is given without <c>--cacert</c>, measured with curl 8.24.0 on Linux
/// (OpenSSL 4.1.1 and 3.6.5) over TCP and HTTP/3: its built-in bundle file and the directory given, neither the default hashed
/// directory nor a file the environment names (BL-7263, ADR-1869).
/// </summary>
[TestClass]
public sealed class CaDirectoryWithoutACaFileTests
{
    private const string Host = "ca-directory-alone.test";

    private static X509Certificate2 s_bundleRoot = null!;

    private static X509Certificate2 s_givenRoot = null!;

    private static X509Certificate2 s_defaultDirectoryRoot = null!;

    private static X509Certificate2 s_environmentRoot = null!;

    private string _directory = null!;

    [ClassInitialize]
    public static void CreateRoots(TestContext context)
    {
        s_bundleRoot = CreateRoot("CN=BL-7263 Bundle Root");
        s_givenRoot = CreateRoot("CN=BL-7263 Given Root");
        s_defaultDirectoryRoot = CreateRoot("CN=BL-7263 Default Directory Root");
        s_environmentRoot = CreateRoot("CN=BL-7263 Environment Root");
    }

    [ClassCleanup]
    public static void DisposeRoots()
    {
        s_bundleRoot.Dispose();
        s_givenRoot.Dispose();
        s_defaultDirectoryRoot.Dispose();
        s_environmentRoot.Dispose();
    }

    [TestInitialize]
    public void CreateDirectories()
    {
        _directory = Directory.CreateTempSubdirectory("curl-ca-directory-alone-").FullName;
        Directory.CreateDirectory(Path.Combine(_directory, "empty"));
        File.WriteAllText(BundleFile, s_bundleRoot.ExportCertificatePem());
        File.WriteAllText(EnvironmentFile, s_environmentRoot.ExportCertificatePem());
        WriteHashed(GivenDirectory, s_givenRoot);
        WriteHashed(DefaultDirectory, s_defaultDirectoryRoot);
    }

    [TestCleanup]
    public void DeleteDirectories() => Directory.Delete(_directory, recursive: true);

    // SSL_CERT_DIR is the --capath of these options: the command line reads it into them (CaCertificateEnvironment).
    [TestMethod]
    [DataRow("given", null, null, true, true, false)]
    [DataRow("empty", null, null, true, false, false)]
    [DataRow("missing", null, null, true, false, false)]
    [DataRow("default", null, null, true, false, true)]
    [DataRow("given|default", null, null, true, true, true)]
    [DataRow("given", "CURL_CA_BUNDLE", "environment.pem", true, true, false)]
    [DataRow("given", "SSL_CERT_FILE", "environment.pem", true, true, false)]
    [DataRow("given", "SSL_CERT_FILE", "", true, true, false)]
    [DataRow("empty", "SSL_CERT_DIR", "given", true, false, false)]
    [DataRow("empty", "SSL_CERT_DIR", "", true, false, false)]
    public void VerifyChain_OnTheOpenSslBuild_AcceptsTheBundleAndTheDirectoryGiven(
        string directories, string? variable, string? value, bool acceptsBundle, bool acceptsGiven, bool acceptsDefaultDirectory)
    {
        var environmentValue = string.IsNullOrEmpty(value) ? value : Path.Combine(_directory, value);
        ServerCertificateVerification Verification(bool isProxy) => new(new TlsClientOptions(CaCertificateDirectory: Named(directories)), false, TimeProvider.System)
        {
            ReadEnvironmentVariable = name => name == variable ? environmentValue : null,
            DefaultCaBundleCandidates = [Path.Combine(_directory, "absent.pem"), BundleFile],
            DefaultCaCertificateDirectory = DefaultDirectory,
            IsProxy = isProxy,
        };

        foreach (var isProxy in (bool[])[false, true])
        {
            Assert.AreEqual(acceptsBundle, Accepts(Verification(isProxy), s_bundleRoot), $"bundle, proxy {isProxy}");
            Assert.AreEqual(acceptsGiven, Accepts(Verification(isProxy), s_givenRoot), $"given, proxy {isProxy}");
            Assert.AreEqual(acceptsDefaultDirectory, Accepts(Verification(isProxy), s_defaultDirectoryRoot), $"default directory, proxy {isProxy}");
            Assert.IsFalse(Accepts(Verification(isProxy), s_environmentRoot), $"environment, proxy {isProxy}");
        }
    }

    // .NET's system store reads the default directory by itself, so the chain must not be built against that store at all.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ReadTrustAnchors_OnTheOpenSslBuild_ReplacesTheSystemStore(bool hasBundle)
    {
        var verification = new ServerCertificateVerification(new TlsClientOptions(CaCertificateDirectory: GivenDirectory), false, TimeProvider.System)
        {
            ReadEnvironmentVariable = _ => null,
            DefaultCaBundleCandidates = hasBundle ? [BundleFile] : [],
        };

        var (chainPolicy, anchorsBesideSystemStore, _) = verification.ReadTrustAnchors();

        Assert.AreEqual(X509ChainTrustMode.CustomRootTrust, chainPolicy!.TrustMode);
        string[] expected = hasBundle ? [s_bundleRoot.Thumbprint, s_givenRoot.Thumbprint] : [s_givenRoot.Thumbprint];
        CollectionAssert.AreEqual(expected, chainPolicy.CustomTrustStore.Select(root => root.Thumbprint).ToArray());
        Assert.IsEmpty(anchorsBesideSystemStore);
    }

    // A bundle curl cannot read is its CA file, so the transfer ends in exit 77 rather than trusting something else.
    [TestMethod]
    public void VerifyChain_WithAnUnusableBundle_IsExit77()
    {
        File.WriteAllText(BundleFile, "no certificate");
        var verification = new ServerCertificateVerification(new TlsClientOptions(CaCertificateDirectory: GivenDirectory), false, TimeProvider.System)
        {
            ReadEnvironmentVariable = _ => null,
            DefaultCaBundleCandidates = [BundleFile],
        };
        using var leaf = CreateLeaf(s_givenRoot);

        Assert.AreEqual(CurlExitCode.SslCacertBadfile, verification.VerifyChain([leaf.RawData], Host).ExitCode);
    }

    // A CA blob replaces the bundle, as before.
    [TestMethod]
    public void VerifyChain_WithACaBlob_TrustsTheBlobAndTheDirectory()
    {
        var options = new TlsClientOptions(CaCertificateDirectory: GivenDirectory, CaCertificateBlob: Encoding.ASCII.GetBytes(s_environmentRoot.ExportCertificatePem()));
        ServerCertificateVerification Verification() => new(options, false, TimeProvider.System) { ReadEnvironmentVariable = _ => null, DefaultCaBundleCandidates = [BundleFile] };

        Assert.IsTrue(Accepts(Verification(), s_environmentRoot));
        Assert.IsTrue(Accepts(Verification(), s_givenRoot));
        Assert.IsFalse(Accepts(Verification(), s_bundleRoot));
    }

    private string BundleFile => Path.Combine(_directory, "bundle.pem");

    private string EnvironmentFile => Path.Combine(_directory, "environment.pem");

    private string GivenDirectory => Path.Combine(_directory, "given");

    private string DefaultDirectory => Path.Combine(_directory, "default");

    private string Named(string directories) =>
        string.Join(Path.PathSeparator, directories.Split('|').Select(name => Path.Combine(_directory, name)));

    private static void WriteHashed(string directory, X509Certificate2 authority)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, OpenSslSubjectNameHash.Of(authority.SubjectName) + ".0"), authority.ExportCertificatePem());
    }

    private static bool Accepts(ServerCertificateVerification verification, X509Certificate2 root)
    {
        using var leaf = CreateLeaf(root);
        var verdict = verification.VerifyChain([leaf.RawData], Host);
        Assert.IsTrue(verdict.IsAccepted || verdict.ExitCode == CurlExitCode.PeerFailedVerification, verdict.ErrorMessage);
        return verdict.IsAccepted;
    }

    private static X509Certificate2 CreateRoot(string subject)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
    }

    private static X509Certificate2 CreateLeaf(X509Certificate2 issuer)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={Host}", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Host);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(issuer, true, false));
        return request.Create(issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10), RandomNumberGenerator.GetBytes(8));
    }
}
