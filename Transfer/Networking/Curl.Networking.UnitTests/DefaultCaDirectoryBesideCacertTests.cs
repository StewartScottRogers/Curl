using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The hashed directory <c>/etc/ssl/certs</c> the OpenSSL build searches beside <c>--cacert</c>, measured with curl 8.24.0 on
/// Linux (OpenSSL 4.1.1) over TCP and HTTP/3, a directory of the test's own standing in for it (BL-7145, ADR-1866).
/// </summary>
[TestClass]
public sealed class DefaultCaDirectoryBesideCacertTests
{
    private const string Host = "default-ca-directory.test";

    private static X509Certificate2 s_directoryRoot = null!;

    private static X509Certificate2 s_fileRoot = null!;

    private static X509Certificate2 s_otherRoot = null!;

    private string _directory = null!;

    [ClassInitialize]
    public static void CreateRoots(TestContext context)
    {
        s_directoryRoot = CreateRoot("CN=BL-7145 Directory Root");
        s_fileRoot = CreateRoot("CN=BL-7145 File Root");
        s_otherRoot = CreateRoot("CN=BL-7145 Other Root");
    }

    [ClassCleanup]
    public static void DisposeRoots()
    {
        s_directoryRoot.Dispose();
        s_fileRoot.Dispose();
        s_otherRoot.Dispose();
    }

    [TestInitialize]
    public void CreateDirectories()
    {
        _directory = Directory.CreateTempSubdirectory("curl-default-ca-directory-").FullName;
        Directory.CreateDirectory(DefaultDirectory);
        Directory.CreateDirectory(EmptyDirectory);
        File.WriteAllText(FileRootFile, s_fileRoot.ExportCertificatePem());
        File.WriteAllText(HashedName(s_directoryRoot, ".0"), s_directoryRoot.ExportCertificatePem());
        File.WriteAllText(Path.Combine(DefaultDirectory, "ca-certificates.crt"), s_otherRoot.ExportCertificatePem());
    }

    [TestCleanup]
    public void DeleteDirectories() => Directory.Delete(_directory, recursive: true);

    // The three servers of the measurement: a root the directory holds under its hashed name, one only the bundle file in the
    // directory holds, and the root --cacert names.
    [TestMethod]
    [DataRow("--cacert", true, false, true)]
    [DataRow("CURL_CA_BUNDLE", true, false, true)]
    [DataRow("--cacert --capath <empty directory>", false, false, true)]
    [DataRow("--cacert --capath <default directory>", true, false, true)]
    [DataRow("--cacert with SSL_CERT_DIR", true, false, true)]
    public void VerifyChain_OnTheOpenSslBuild_AcceptsTheRootsCurlAccepts(string trust, bool acceptsDirectoryRoot, bool acceptsBundleRoot, bool acceptsFileRoot)
    {
        Assert.AreEqual(acceptsDirectoryRoot, Accepts(trust, s_directoryRoot), "directory root");
        Assert.AreEqual(acceptsBundleRoot, Accepts(trust, s_otherRoot), "bundle root");
        Assert.AreEqual(acceptsFileRoot, Accepts(trust, s_fileRoot), "file root");
    }

    // CURLOPT_CAINFO_BLOB was not measured, so it trusts what it did: the blob alone.
    [TestMethod]
    public void VerifyChain_WithACaBlob_TrustsTheBlobAlone()
    {
        var options = new TlsClientOptions(CaCertificateBlob: Encoding.ASCII.GetBytes(s_fileRoot.ExportCertificatePem()));

        Assert.IsTrue(Verify(options, s_fileRoot).IsAccepted);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, Verify(options, s_directoryRoot).ExitCode);
    }

    // curl's Windows builds have no default directory: the Schannel build over TCP, and over QUIC the build
    // judged as the OpenSSL one.
    [TestMethod]
    [DataRow(true, true, DisplayName = "Schannel build")]
    [DataRow(false, false, DisplayName = "no default directory")]
    public void ReadTrustAnchors_WhereCurlHasNoDefaultDirectory_TrustsTheCaFileAlone(bool matchesSchannelBuild, bool hasDefaultDirectory)
    {
        var verification = Verification(new TlsClientOptions(CaCertificateFile: FileRootFile), matchesSchannelBuild, hasDefaultDirectory, _ => null);

        var (chainPolicy, _, _) = verification.ReadTrustAnchors();

        Assert.AreEqual(s_fileRoot.Thumbprint, chainPolicy!.CustomTrustStore.Single().Thumbprint);
    }

    // curl looks for a list of the directory root's in the directory too, once --crlfile asks for the check.
    [TestMethod]
    [DataRow(null, "SSL certificate problem: unable to get certificate CRL")]
    [DataRow(false, null)]
    [DataRow(true, "SSL certificate problem: certificate revoked")]
    public void VerifyChain_WithACrlFile_ReadsTheDefaultDirectorysHashedLists(bool? listRevokesTheServer, string? expected)
    {
        using var leaf = CreateLeaf(s_directoryRoot);
        var listFile = Path.Combine(_directory, "lists.pem");
        File.WriteAllText(listFile, List(s_fileRoot, revoked: null));
        if (listRevokesTheServer is { } revokes)
        {
            File.WriteAllText(HashedName(s_directoryRoot, ".r0"), List(s_directoryRoot, revokes ? leaf : null));
        }

        var verdict = Verification(new TlsClientOptions(CaCertificateFile: FileRootFile, CertificateRevocationListFile: listFile), false, true, _ => null)
            .VerifyChain([leaf.RawData], Host);

        Assert.AreEqual(expected, verdict.ErrorMessage);
        Assert.AreEqual(expected is null, verdict.IsAccepted);
    }

    // The Windows build runs QUIC on LibreSSL, judged as the OpenSSL build, but names and searches no default directory.
    [TestMethod]
    [DataRow(true, null)]
    [DataRow(false, "/etc/ssl/certs")]
    public void DefaultCaCertificateDirectory_OfAQuicDialer_IsNoneOnTheWindowsBuild(bool matchesSchannelBuild, string? expected)
    {
        var dialer = new QuicDialer(new QuicServerChannelOpener(), new TlsClientOptions(), matchesSchannelBuild, TimeProvider.System, Curl.Tls.SystemTlsRandomSource.Instance);

        Assert.AreEqual(expected, dialer.DefaultCaCertificateDirectory);
    }

    private string DefaultDirectory => Path.Combine(_directory, "certs");

    private string EmptyDirectory => Path.Combine(_directory, "empty");

    private string FileRootFile => Path.Combine(_directory, "file-root.pem");

    private string HashedName(X509Certificate2 authority, string extension) =>
        Path.Combine(DefaultDirectory, OpenSslSubjectNameHash.Of(authority.SubjectName) + extension);

    private bool Accepts(string trust, X509Certificate2 root)
    {
        var file = trust == "CURL_CA_BUNDLE" ? null : FileRootFile;
        var directory = trust switch
        {
            "--cacert --capath <empty directory>" => EmptyDirectory,
            "--cacert --capath <default directory>" => DefaultDirectory,
            _ => null,
        };
        string? ReadVariable(string name) => (trust, name) switch
        {
            ("CURL_CA_BUNDLE", "CURL_CA_BUNDLE") => FileRootFile,
            ("--cacert with SSL_CERT_DIR", "SSL_CERT_DIR") => EmptyDirectory,
            _ => null,
        };
        return Verify(new TlsClientOptions(CaCertificateFile: file, CaCertificateDirectory: directory), root, ReadVariable).IsAccepted;
    }

    private ServerCertificateChainVerdict Verify(TlsClientOptions options, X509Certificate2 root, Func<string, string?>? readVariable = null)
    {
        using var leaf = CreateLeaf(root);
        return Verification(options, false, true, readVariable ?? (_ => null)).VerifyChain([leaf.RawData], Host);
    }

    private ServerCertificateVerification Verification(TlsClientOptions options, bool matchesSchannelBuild, bool hasDefaultDirectory, Func<string, string?> readVariable) =>
        new(options, matchesSchannelBuild, TimeProvider.System)
        {
            ReadEnvironmentVariable = readVariable,
            DefaultCaBundleCandidates = [],
            DefaultCaCertificateDirectory = hasDefaultDirectory ? DefaultDirectory : null,
        };

    private static X509Certificate2 CreateRoot(string subject)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
    }

    private static X509Certificate2 CreateLeaf(X509Certificate2 issuer)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={Host}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Host);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(issuer, true, false));
        return request.Create(issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10), RandomNumberGenerator.GetBytes(8));
    }

    private static string List(X509Certificate2 issuer, X509Certificate2? revoked)
    {
        var builder = new CertificateRevocationListBuilder();
        if (revoked is not null)
        {
            builder.AddEntry(revoked);
        }

        var now = DateTimeOffset.UtcNow;
        return PemEncoding.WriteString("X509 CRL", builder.Build(issuer, 1, now.AddDays(1), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, now.AddHours(-1)));
    }
}
