using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Conformance.Extended.Harness;

namespace Curl.Conformance.Extended.UnitTests.Harness;

/// <summary>
/// Pins that <see cref="ReferenceCertificate" /> presents one certificate per host name (BL-7114): .NET caches a TLS
/// credential per certificate thumbprint for the whole process and, each time the cache reaches a multiple of 32
/// entries, releases and retakes every one, which throws <see cref="ObjectDisposedException" /> in one handshake when
/// another releases a credential's last reference at that moment. A new certificate per route added an entry per run.
/// </summary>
[TestClass]
public sealed class ReferenceCertificateTests
{
    /// <summary>Deletes the key files of the certificates no test disposed, before the test runner ends the process (BL-7586).</summary>
    [AssemblyCleanup]
    public static void DeleteKeyFilesAfterTheLastTest() => TlsServerCertificateKeys.DeleteSharedKeyFiles();

    [TestMethod]
    public void CreateSelfSigned_CalledAgainForAHost_AddsNoNewCredentialCacheKey()
    {
        string first;
        using (X509Certificate2 disposed = ReferenceCertificate.CreateSelfSigned("localhost"))
        {
            first = disposed.Thumbprint;
        }

        using X509Certificate2 certificate = ReferenceCertificate.CreateSelfSigned("localhost");

        Assert.AreEqual(first, certificate.Thumbprint);
        using RSA key = certificate.GetRSAPrivateKey()!;
        Assert.IsNotEmpty(key.SignData([1, 2, 3], HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [TestMethod]
    public void CreateSelfSigned_ForTwoHosts_GivesEachItsOwnCertificate()
    {
        using X509Certificate2 one = ReferenceCertificate.CreateSelfSigned("one.test");
        using X509Certificate2 other = ReferenceCertificate.CreateSelfSigned("other.test");

        Assert.AreNotEqual(one.Thumbprint, other.Thumbprint);
        Assert.AreEqual("CN=other.test", other.Subject);
    }
}
