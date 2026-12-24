using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Roots that share a subject name but not a key, trusted together. curl 8.24.0 (OpenSSL 4.1.1 and 3.6.5, and LibreSSL over QUIC on
/// Windows) accepts a server signed by either one of a file or of a directory, in any order, when the certificates carry key
/// identifiers (BL-7146). Without them it tries one root of the name, which is not pinned here. It never looks in a directory for a
/// name the file or an earlier directory holds, so a root there is not used (BL-7293).
/// </summary>
[TestClass]
public sealed class SameNamedRootsTests
{
    private const string Host = "same-named-roots.test";

    private const string RootName = "CN=Same Named Root";

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("curl-same-named-roots-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("--cacert", true, false)]
    [DataRow("--cacert", false, false)]
    [DataRow("--capath", true, false)]
    [DataRow("--capath", false, false)]
    [DataRow("--cacert", true, true, DisplayName = "--cacert, signer first, beside the Windows stores")]
    [DataRow("--cacert", false, true, DisplayName = "--cacert, signer last, beside the Windows stores")]
    [DataRow("--capath", true, true, DisplayName = "--capath, signer first, beside the Windows stores")]
    [DataRow("--capath", false, true, DisplayName = "--capath, signer last, beside the Windows stores")]
    public void VerifyChain_AServerSignedByEitherOfTwoRootsOfOneName_IsAccepted(string option, bool signerFirst, bool besideTheWindowsStores)
    {
        using var signer = CreateRoot();
        using var other = CreateRoot();
        using var leaf = CreateLeaf(signer);
        X509Certificate2[] roots = signerFirst ? [signer, other] : [other, signer];
        var options = option == "--cacert"
            ? new TlsClientOptions(CaCertificateFile: WriteFile(roots))
            : new TlsClientOptions(CaCertificateDirectory: WriteHashedFiles(roots));

        var verdict = Verification(options, besideTheWindowsStores).VerifyChain([leaf.RawData], Host);

        Assert.IsTrue(verdict.IsAccepted, verdict.ErrorMessage);
    }

    [TestMethod]
    [DataRow(RootName, false)]
    [DataRow(RootName, true)]
    [DataRow("CN=same  NAMED root", false, DisplayName = "the name in other letter case and spacing")]
    public void VerifyChain_AServerSignedByADirectoryRootWhoseNameTheFileHolds_IsRefused(string nameInTheFile, bool besideTheWindowsStores)
    {
        using var signer = CreateRoot();
        using var other = CreateRoot(nameInTheFile);
        using var leaf = CreateLeaf(signer);
        var options = new TlsClientOptions(CaCertificateFile: WriteFile([other]), CaCertificateDirectory: WriteHashedFiles([signer]));

        var verdict = Verification(options, besideTheWindowsStores).VerifyChain([leaf.RawData], Host);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, verdict.ExitCode, verdict.ErrorMessage);
    }

    [TestMethod]
    [DataRow(RootName, RootName, true)]
    [DataRow("CN=Another Root", RootName, false)]
    [DataRow("CN=Another Root", RootName, true)]
    public void VerifyChain_AFileRootAndADirectoryRoot_AcceptsAServerOfEachThatCurlLooksUp(string nameInTheFile, string nameInTheDirectory, bool signedByTheFilesRoot)
    {
        using var inTheFile = CreateRoot(nameInTheFile);
        using var inTheDirectory = CreateRoot(nameInTheDirectory);
        using var leaf = CreateLeaf(signedByTheFilesRoot ? inTheFile : inTheDirectory);
        var options = new TlsClientOptions(CaCertificateFile: WriteFile([inTheFile]), CaCertificateDirectory: WriteHashedFiles([inTheDirectory]));

        var verdict = Verification(options, besideTheWindowsStores: false).VerifyChain([leaf.RawData], Host);

        Assert.IsTrue(verdict.IsAccepted, verdict.ErrorMessage);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void VerifyChain_TwoDirectoriesThatHoldOneName_UsesTheFirstAlone(bool signerInTheFirst)
    {
        using var signer = CreateRoot();
        using var other = CreateRoot();
        using var leaf = CreateLeaf(signer);
        var signers = WriteHashedFiles([signer], "signer");
        var others = WriteHashedFiles([other], "other");
        var directories = signerInTheFirst ? new[] { signers, others } : [others, signers];
        var options = new TlsClientOptions(CaCertificateDirectory: string.Join(Path.PathSeparator, directories));

        var verdict = Verification(options, besideTheWindowsStores: false).VerifyChain([leaf.RawData], Host);

        Assert.AreEqual(signerInTheFirst, verdict.IsAccepted, verdict.ErrorMessage);
    }

    [TestMethod]
    public void VerifyChain_AServerSignedByADirectoryRootWhoseNameTheDefaultBundleHolds_IsRefused()
    {
        using var signer = CreateRoot();
        using var other = CreateRoot();
        using var leaf = CreateLeaf(signer);
        var verification = new ServerCertificateVerification(new TlsClientOptions(CaCertificateDirectory: WriteHashedFiles([signer])), matchesSchannelBuild: false, TimeProvider.System)
        {
            IsOverQuic = OperatingSystem.IsWindows(),
            DefaultCaBundleCandidates = [WriteFile([other])],
            DefaultCaCertificateDirectory = null,
            ReadEnvironmentVariable = _ => null,
        };

        var verdict = verification.VerifyChain([leaf.RawData], Host);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, verdict.ExitCode, verdict.ErrorMessage);
    }

    // The server's own certificate, trusted by itself in the directory, is not looked up either.
    [TestMethod]
    [DataRow($"CN={Host}", false)]
    [DataRow("CN=Another Root", true)]
    public void VerifyChain_AServersOwnCertificateInTheDirectory_IsTrustedUnlessTheFileHoldsItsName(string nameInTheFile, bool isAccepted)
    {
        using var inTheFile = CreateRoot(nameInTheFile);
        using var own = CreateSelfSignedLeaf();
        var options = new TlsClientOptions(CaCertificateFile: WriteFile([inTheFile]), CaCertificateDirectory: WriteHashedFiles([own]));

        var verdict = Verification(options, besideTheWindowsStores: false).VerifyChain([own.RawData], Host);

        Assert.AreEqual(isAccepted, verdict.IsAccepted, verdict.ErrorMessage);
    }

    // The name alone is not trust: a root that did not sign the server's certificate does not anchor it.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void VerifyChain_AServerSignedByAnotherRootOfTheTrustedName_IsRefused(bool besideTheWindowsStores)
    {
        using var signer = CreateRoot();
        using var other = CreateRoot();
        using var leaf = CreateLeaf(signer);

        var verdict = Verification(new TlsClientOptions(CaCertificateFile: WriteFile([other])), besideTheWindowsStores).VerifyChain([leaf.RawData, signer.RawData], Host);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, verdict.ExitCode, verdict.ErrorMessage);
    }

    // On Windows Curl judges as this build only over HTTP/3. Over TCP, Windows naming the wrong root of a name would be exit 35 (ADR-1817).
    private static ServerCertificateVerification Verification(TlsClientOptions options, bool besideTheWindowsStores) =>
        new(options, matchesSchannelBuild: false, TimeProvider.System)
        {
            IsOverQuic = OperatingSystem.IsWindows(),
            TrustsOwnRootsBesideTheWindowsStores = besideTheWindowsStores,
            DefaultCaCertificateDirectory = null,
            ReadEnvironmentVariable = _ => null,
        };

    private string WriteFile(X509Certificate2[] roots)
    {
        var file = Path.Combine(_directory, "roots.pem");
        File.WriteAllText(file, string.Join('\n', roots.Select(root => root.ExportCertificatePem())));
        return file;
    }

    private string WriteHashedFiles(X509Certificate2[] roots, string name = "hashed")
    {
        var directory = Directory.CreateDirectory(Path.Combine(_directory, name)).FullName;
        for (var number = 0; number < roots.Length; number++)
        {
            File.WriteAllText(Path.Combine(directory, $"{OpenSslSubjectNameHash.Of(roots[number].SubjectName)}.{number}"), roots[number].ExportCertificatePem());
        }

        return directory;
    }

    private static X509Certificate2 CreateRoot(string name = RootName)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(name, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(30));
    }

    private static X509Certificate2 CreateSelfSignedLeaf()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={Host}", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Host);
        request.CertificateExtensions.Add(names.Build());
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10));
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
