using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins <see cref="SchannelCommonNameCheck" />: when the Schannel build falls back to the
/// common name, and curl's <c>Curl_cert_hostcheck</c> matching, wildcards included.
/// </summary>
[TestClass]
public sealed class SchannelCommonNameCheckTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("localhost", "localhost")]
    [DataRow("LocalHost", "localhost")]
    [DataRow("localhost", "localhost.")]
    [DataRow("*.example.com", "www.example.com")]
    [DataRow("*.Example.com", "WWW.example.COM")]
    public void PatternMatchesHost_WithAMatchingPattern_IsTrue(string pattern, string host)
    {
        Diagnostics.Arrange("pattern, host", $"{pattern}, {host}");

        var matches = SchannelCommonNameCheck.PatternMatchesHost(pattern, host);

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", true, matches);

        Assert.IsTrue(SchannelCommonNameCheck.PatternMatchesHost(pattern, host));
    }

    [TestMethod]
    [DataRow("", "localhost")]
    [DataRow("localhost", "")]
    [DataRow("localhost", "otherhost")]
    [DataRow("*.com", "example.com")]
    [DataRow("localhost.", "localhost")]
    [DataRow("localhost.", "localhost.")]
    [DataRow("*.example.com.", "www.example.com")]
    [DataRow("*.example.com", "example")]
    [DataRow("*.example.com", "a.b.example.com")]
    [DataRow("*.0.0.1", "127.0.0.1")]
    [DataRow("w*.example.com", "www.example.com")]
    public void PatternMatchesHost_WithAPatternThatDoesNotMatch_IsFalse(string pattern, string host)
    {
        Diagnostics.Arrange("pattern, host", $"{pattern}, {host}");

        var matches = SchannelCommonNameCheck.PatternMatchesHost(pattern, host);

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", false, matches);

        Assert.IsFalse(SchannelCommonNameCheck.PatternMatchesHost(pattern, host));
    }

    // unit1397's first row: curl's wildcard must stand for at least one character, so an
    // empty left-most host label matches nothing (BL-2911).
    [TestMethod]
    public void PatternMatchesHost_WildcardAgainstAnEmptyLeftMostLabel_IsFalse()
    {
        Diagnostics.Arrange("pattern, host", "*.hello.com, .hello.com");

        var matches = SchannelCommonNameCheck.PatternMatchesHost("*.hello.com", ".hello.com");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", false, matches);

        Assert.IsFalse(matches);
    }

    // The wildcard stands for at least one character, so a one-character left-most label
    // is the shortest host it matches (AF-0637).
    [TestMethod]
    public void PatternMatchesHost_WildcardAgainstAOneCharacterLeftMostLabel_IsTrue()
    {
        Diagnostics.Arrange("pattern, host", "*.hello.com, a.hello.com");

        var matches = SchannelCommonNameCheck.PatternMatchesHost("*.hello.com", "a.hello.com");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", true, matches);

        Assert.IsTrue(matches);
    }

    [TestMethod]
    public void CommonNameMatches_WithOnlyAnIpAlternativeNameAndTheHostAsCommonName_IsTrue()
    {
        using var certificate = CreateCertificate("CN=localhost", names => names.AddIpAddress(IPAddress.Loopback));

        Diagnostics.Arrange("subject, alternative names, host", "CN=localhost, IP 127.0.0.1, localhost");

        var matches = SchannelCommonNameCheck.CommonNameMatches(certificate, "localhost");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", true, matches);

        Assert.IsTrue(SchannelCommonNameCheck.CommonNameMatches(certificate, "localhost"));
    }

    [TestMethod]
    public void CommonNameMatches_WithoutAlternativeNamesAndTheHostAsCommonName_IsTrue()
    {
        using var certificate = CreateCertificate("CN=localhost", addNames: null);

        Diagnostics.Arrange("subject, alternative names, host", "CN=localhost, none, localhost");

        var matches = SchannelCommonNameCheck.CommonNameMatches(certificate, "localhost");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", true, matches);

        Assert.IsTrue(SchannelCommonNameCheck.CommonNameMatches(certificate, "localhost"));
    }

    [TestMethod]
    [DataRow("localhost.", "localhost", false)]
    [DataRow("localhost.", "localhost.", false)]
    [DataRow("localhost", "localhost.", true)]
    [DataRow("other.example.", "localhost", false)]
    [DataRow("localhost.", "127.0.0.1", false)]
    public void DnsAlternativeNameMatches_WithATrailingDot_IgnoresItOnTheHostNotOnTheName(string name, string host, bool expected)
    {
        using var certificate = CreateCertificate("CN=other", names => names.AddDnsName(name));

        Diagnostics.Arrange("alternative name, host", $"{name}, {host}");

        var matches = SchannelCommonNameCheck.DnsAlternativeNameMatches(certificate, host);

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", expected, matches);

        Assert.AreEqual(expected, matches);
    }

    [TestMethod]
    public void DnsAlternativeNameMatches_WithoutAlternativeNames_IsFalse()
    {
        using var certificate = CreateCertificate("CN=localhost", addNames: null);

        Diagnostics.Arrange("subject, alternative names, host", "CN=localhost, none, localhost");

        var matches = SchannelCommonNameCheck.DnsAlternativeNameMatches(certificate, "localhost");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", false, matches);

        Assert.IsFalse(matches);
    }

    [TestMethod]
    public void CommonNameMatches_WithADnsAlternativeName_IsFalse()
    {
        using var certificate = CreateCertificate("CN=localhost", names => names.AddDnsName("other.example"));

        Diagnostics.Arrange("subject, alternative names, host", "CN=localhost, DNS other.example, localhost");

        var matches = SchannelCommonNameCheck.CommonNameMatches(certificate, "localhost");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", false, matches);

        Assert.IsFalse(SchannelCommonNameCheck.CommonNameMatches(certificate, "localhost"));
    }

    [TestMethod]
    public void CommonNameMatches_WithAnIpLiteralTarget_IsFalse()
    {
        using var certificate = CreateCertificate("CN=127.0.0.1", addNames: null);

        Diagnostics.Arrange("subject, alternative names, host", "CN=127.0.0.1, none, 127.0.0.1");

        var matches = SchannelCommonNameCheck.CommonNameMatches(certificate, "127.0.0.1");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", false, matches);

        Assert.IsFalse(SchannelCommonNameCheck.CommonNameMatches(certificate, "127.0.0.1"));
    }

    [TestMethod]
    public void CommonNameMatches_WithAnotherHost_IsFalse()
    {
        using var certificate = CreateCertificate("CN=localhost", names => names.AddIpAddress(IPAddress.Loopback));

        Diagnostics.Arrange("subject, alternative names, host", "CN=localhost, IP 127.0.0.1, wrong.example");

        var matches = SchannelCommonNameCheck.CommonNameMatches(certificate, "wrong.example");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", false, matches);

        Assert.IsFalse(SchannelCommonNameCheck.CommonNameMatches(certificate, "wrong.example"));
    }

    [TestMethod]
    public void CommonNameMatches_WithAnIssuedCertificateWhoseSubjectNamesTheHost_IsTrue()
    {
        using var certificate = CreateIssuedCertificate("CN=localhost", "CN=Test Authority");

        Diagnostics.Arrange("subject, issuer, alternative names, host", "CN=localhost, CN=Test Authority, none, localhost");

        var matches = SchannelCommonNameCheck.CommonNameMatches(certificate, "localhost");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", true, matches);

        Assert.IsTrue(matches);
    }

    [TestMethod]
    public void CommonNameMatches_WithAnIssuedCertificateWhoseIssuerNamesTheHost_IsFalse()
    {
        using var certificate = CreateIssuedCertificate("CN=other.example", "CN=localhost");

        Diagnostics.Arrange("subject, issuer, alternative names, host", "CN=other.example, CN=localhost, none, localhost");

        var matches = SchannelCommonNameCheck.CommonNameMatches(certificate, "localhost");

        Diagnostics.Act("matches", matches);
        Diagnostics.Assert("matches", false, matches);

        Assert.IsFalse(matches);
    }

    // A leaf with no subjectAltName, signed by a separate certificate authority, so its
    // issuer name differs from its subject name (AF-0031, AF-0037).
    private static X509Certificate2 CreateIssuedCertificate(string subject, string issuer)
    {
        using var authorityKey = ECDsa.Create();
        var authorityRequest = new CertificateRequest(issuer, authorityKey, HashAlgorithmName.SHA256);
        authorityRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        authorityRequest.CertificateExtensions.Add(
            new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.DigitalSignature, critical: true));
        using var authority = authorityRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(2));

        using var leafKey = ECDsa.Create();
        var leafRequest = new CertificateRequest(subject, leafKey, HashAlgorithmName.SHA256);
        return leafRequest.Create(
            authority,
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1),
            [1, 2, 3, 4, 5, 6, 7, 8]);
    }

    private static X509Certificate2 CreateCertificate(string subject, Action<SubjectAlternativeNameBuilder>? addNames)
    {
        using var key = ECDsa.Create();
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        if (addNames is not null)
        {
            var names = new SubjectAlternativeNameBuilder();
            addNames(names);
            request.CertificateExtensions.Add(names.Build());
        }

        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }
}
