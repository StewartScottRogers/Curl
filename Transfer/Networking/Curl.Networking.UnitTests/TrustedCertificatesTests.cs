using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>The trusted certificates of one name, which <c>--mldsa-verify</c> ends a chain at (BL-7035, ADR-1782).</summary>
[TestClass]
public sealed class TrustedCertificatesTests
{
    private static readonly X509Certificate2 Listed = Root("CN=listed");

    private static readonly X509Certificate2 Other = Root("CN=other");

    [TestMethod]
    public void Named_CaCertificateFile_GivesOnlyItsCertificatesOfThatName()
    {
        TlsClientOptions options = new(CaCertificateBlob: PemOf(Other, Listed));

        CollectionAssert.AreEqual(Listed.RawData, TrustedCertificates.Named(Listed.SubjectName.RawData, options).Single().ToArray());
        Assert.IsEmpty(TrustedCertificates.Named(Root("CN=absent").SubjectName.RawData, options));
    }

    [TestMethod]
    public void Named_UnderInsecure_GivesNone() =>
        Assert.IsEmpty(TrustedCertificates.Named(Listed.SubjectName.RawData, new TlsClientOptions(Insecure: true, CaCertificateBlob: PemOf(Listed))));

    [TestMethod]
    public void Named_CaCertificateFileThatDoesNotExist_GivesNone() =>
        Assert.IsEmpty(TrustedCertificates.Named(Listed.SubjectName.RawData, new TlsClientOptions(CaCertificateFile: Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()))));

    [TestMethod]
    public void Named_NullOptions_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => TrustedCertificates.Named(Listed.SubjectName.RawData, null!));

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TrustedCertificatesNamed_CaCertificatesGiven_LeavesOutTheSystemRoots(bool matchesSchannelBuild)
    {
        ServerCertificateVerification verification = new(new TlsClientOptions(CaCertificateBlob: PemOf(Other)), matchesSchannelBuild, TimeProvider.System) { ReadSystemRoots = () => [Listed] };

        Assert.IsEmpty(verification.TrustedCertificatesNamed(Listed.SubjectName.RawData));
    }

    [TestMethod]
    public void TrustedCertificatesNamed_NoCaCertificates_GivesTheSystemRootOfThatName()
    {
        ServerCertificateVerification verification = new(new TlsClientOptions(), matchesSchannelBuild: true, TimeProvider.System) { ReadSystemRoots = () => [Other, Listed] };

        CollectionAssert.AreEqual(Listed.RawData, verification.TrustedCertificatesNamed(Listed.SubjectName.RawData).Single().ToArray());
    }

    [TestMethod]
    public void ReadSystemRoots_ByDefault_ReadsThePlatformsStores()
    {
        ServerCertificateVerification verification = new(new TlsClientOptions(), matchesSchannelBuild: true, TimeProvider.System);

        Assert.IsTrue(verification.ReadSystemRoots().All(root => root.RawData.Length != 0));
    }

    private static X509Certificate2 Root(string name)
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        CertificateRequest request = new(name, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        return request.CreateSelfSigned(DateTimeOffset.UnixEpoch, new DateTimeOffset(2049, 1, 1, 0, 0, 0, TimeSpan.Zero));
    }

    private static ReadOnlyMemory<byte> PemOf(params X509Certificate2[] certificates) =>
        System.Text.Encoding.ASCII.GetBytes(string.Join('\n', certificates.Select(certificate => certificate.ExportCertificatePem())));
}
