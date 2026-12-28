using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Tls;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// STD-599: a host name .NET calls invalid, one starting <c>_</c> or with a 64-character label, is matched by
/// <see cref="HandBuiltCertificateVerifier" /> as curl 8.24.0 matches it, instead of ending the handshake with exit 35.
/// </summary>
[TestClass]
public sealed class HandBuiltCertificateHostNameDotNetRefusesTests
{
    private const string SixtyFourCharacterLabel = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [TestMethod]
    [DataRow("_x.ex.test", true)]
    [DataRow("_x.ex.test.", true)]
    [DataRow(SixtyFourCharacterLabel + ".ex.test", true)]
    [DataRow(".ex.test", false)]
    [DataRow("a..ex.test", false)]
    public void Verify_AHostNameDotNetCallsInvalid_IsMatchedAgainstTheDnsNames(string host, bool accepted)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=server", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("*.ex.test");
        request.CertificateExtensions.Add(names.Build());
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var verifier = new HandBuiltCertificateVerifier(
            new ServerCertificateVerification(new TlsClientOptions(Insecure: true, ChecksHostNameWhenInsecure: true), false, TimeProvider.System),
            null,
            [],
            null,
            host);

        var verdict = verifier.Verify(new ServerCertificateChain([certificate.RawData], host, null));

        Assert.AreEqual(accepted, verdict.IsAccepted);
    }
}
