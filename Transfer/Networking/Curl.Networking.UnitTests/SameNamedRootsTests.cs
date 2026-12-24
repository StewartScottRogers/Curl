using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Roots that share a subject name but not a key, trusted together. curl 8.24.0 (OpenSSL 4.1.1 and 3.6.5, and LibreSSL over QUIC on
/// Windows) accepts a server signed by either one of a file or of a directory, in any order, when the certificates carry key
/// identifiers (BL-7146). Without them it tries one root of the name, and it never looks in the directory for a name the file
/// holds, so neither case is pinned here.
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

    private static ServerCertificateVerification Verification(TlsClientOptions options, bool besideTheWindowsStores) =>
        new(options, matchesSchannelBuild: false, TimeProvider.System)
        {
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

    private string WriteHashedFiles(X509Certificate2[] roots)
    {
        for (var number = 0; number < roots.Length; number++)
        {
            File.WriteAllText(Path.Combine(_directory, $"{OpenSslSubjectNameHash.Of(roots[number].SubjectName)}.{number}"), roots[number].ExportCertificatePem());
        }

        return _directory;
    }

    private static X509Certificate2 CreateRoot()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(RootName, key, HashAlgorithmName.SHA256);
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
