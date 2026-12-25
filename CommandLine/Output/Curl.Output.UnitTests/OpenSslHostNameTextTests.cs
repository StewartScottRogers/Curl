using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Testing;

namespace Curl.Output;

/// <summary>
/// Pins <see cref="OpenSslHostNameText"/> to <c>ossl_verifyhost</c> in curl 8.24.0's
/// <c>lib/vtls/openssl.c</c> and <c>hostmatch</c> in <c>lib/vtls/hostcheck.c</c> for the
/// cases the measured exchanges in BL-405's Notes do not reach.
/// </summary>
[TestClass]
public sealed class OpenSslHostNameTextTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("*.example.test", "a.example.test", true)]
    [DataRow("*.example.test.", "a.example.test", false)]
    [DataRow("example.test", "EXAMPLE.test.", true)]
    [DataRow("example.test.", "example.test", false)]
    [DataRow("example.test.", "example.test.", false)]
    [DataRow("*.example.test", "a.b.example.test", false)]
    [DataRow("*.example.test", "example.test", false)]
    [DataRow("*.example.test", "nodot", false)]
    [DataRow("*.example.test", ".example.test", false)]
    [DataRow("*.test", "a.test", false)]
    [DataRow("*.test", "*.test", true)]
    [DataRow("a*.example.test", "ab.example.test", false)]
    public void Matches_DnsAlternativeName_FollowsRfc6125AsCurlDoes(string pattern, string hostName, bool expected)
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("DNS alternative name", pattern);
        diagnostics.Arrange("host name", hostName);
        using var certificate = Certificate("CN=x", names => names.AddDnsName(pattern));

        bool actual = OpenSslHostNameText.Matches(certificate, hostName, out var line) && line!.Contains(pattern, StringComparison.Ordinal);

        diagnostics.Act("matches", actual);
        diagnostics.Act("line", line);
        diagnostics.Assert("matches", expected, actual);
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow("::1", "  subjectAltName: \"::1\" matches cert's IP address!", true)]
    [DataRow("::2", " subjectAltName does not match IPv6 address ::2", false)]
    [DataRow("127.0.0.1", " subjectAltName does not match IPv4 address 127.0.0.1", false)]
    [DataRow("localhost", " subjectAltName does not match hostname localhost", false)]
    public void Matches_IpAlternativeName_ComparesAddressesOnly(string hostName, string expectedLine, bool expected)
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("IP alternative name", IPAddress.IPv6Loopback);
        diagnostics.Arrange("host name", hostName);
        using var certificate = Certificate("CN=localhost", names => names.AddIpAddress(IPAddress.IPv6Loopback));

        bool actual = OpenSslHostNameText.Matches(certificate, hostName, out var line);

        Report(diagnostics, expected, actual, expectedLine, line);
        Assert.AreEqual(expected, actual);
        Assert.AreEqual(expectedLine, line);
    }

    [TestMethod]
    public void Matches_IpHostAndDnsAlternativeNamesOnly_DoesNotTryTheNames()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("DNS alternative name", "127.0.0.1");
        diagnostics.Arrange("host name", "127.0.0.1");
        using var certificate = Certificate("CN=x", names => names.AddDnsName("127.0.0.1"));

        bool actual = OpenSslHostNameText.Matches(certificate, "127.0.0.1", out var line);

        Report(diagnostics, false, actual, " subjectAltName does not match IPv4 address 127.0.0.1", line);
        Assert.IsFalse(actual);
        Assert.AreEqual(" subjectAltName does not match IPv4 address 127.0.0.1", line);
    }

    [TestMethod]
    public void Matches_ShortIpv4Form_IsAHostName()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("DNS alternative name", "127.1");
        diagnostics.Arrange("host name", "127.1");
        using var certificate = Certificate("CN=x", names => names.AddDnsName("127.1"));

        bool actual = OpenSslHostNameText.Matches(certificate, "127.1", out var line);

        diagnostics.Act("matches", actual);
        diagnostics.Act("line", line);
        diagnostics.Assert("matches", true, actual);
        Assert.IsTrue(actual);
    }

    [TestMethod]
    [DataRow("CN=localhost", "localhost", " subjectAltName does not match hostname localhost")]
    [DataRow("CN=first, CN=localhost", "localhost", " subjectAltName does not match hostname localhost")]
    [DataRow("O=no common name", "localhost", " subjectAltName does not match hostname localhost")]
    [DataRow("CN=*.0.0.1", "127.0.0.1", " subjectAltName does not match IPv4 address 127.0.0.1")]
    [DataRow("CN=::1", "::1", " subjectAltName does not match IPv6 address ::1")]
    public void Matches_NoAlternativeNames_NeverUsesTheCommonName(string subject, string hostName, string expectedLine)
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("subject", subject);
        diagnostics.Arrange("host name", hostName);
        using var certificate = Certificate(subject, alternativeNames: null);

        bool actual = OpenSslHostNameText.Matches(certificate, hostName, out var line);

        Report(diagnostics, false, actual, expectedLine, line);
        Assert.IsFalse(actual);
        Assert.AreEqual(expectedLine, line);
    }

    [TestMethod]
    public void Matches_AlternativeNamesWithoutDnsOrIp_NeverUsesTheCommonName()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("subject", "CN=localhost");
        diagnostics.Arrange("email alternative name", "a@example.test");
        using var certificate = Certificate("CN=localhost", names => names.AddEmailAddress("a@example.test"));

        bool actual = OpenSslHostNameText.Matches(certificate, "localhost", out var line);

        Report(diagnostics, false, actual, " subjectAltName does not match hostname localhost", line);
        Assert.IsFalse(actual);
        Assert.AreEqual(" subjectAltName does not match hostname localhost", line);
    }

    [TestMethod]
    public void Matches_DnsAlternativeNameHoldingNul_IsSkipped()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("alternative name", "localhost<NUL>.evil");
        using var certificate = CertificateWithRawDnsName("localhost\0.evil");

        bool actual = OpenSslHostNameText.Matches(certificate, "localhost", out var line);

        Report(diagnostics, false, actual, " subjectAltName does not match hostname localhost", line);
        Assert.IsFalse(actual);
        Assert.AreEqual(" subjectAltName does not match hostname localhost", line);
    }

    [TestMethod]
    [DataRow("", "localhost")]
    [DataRow("localhost", "")]
    public void Matches_EmptyNameOrHost_NeverMatches(string dnsName, string hostName)
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("alternative name", dnsName);
        using var certificate = CertificateWithRawDnsName(dnsName);

        bool actual = OpenSslHostNameText.Matches(certificate, hostName, out var line);

        diagnostics.Act("matches", actual);
        diagnostics.Act("line", line);
        Assert.IsFalse(actual);
    }

    [TestMethod]
    public void Matches_SubjectAlternativeNameExtensionAbsent_ListsNoNames()
    {
        TestDiagnostics diagnostics = TestDiagnostics.For(TestContext);
        using var certificate = Certificate("CN=localhost", alternativeNames: null);

        bool actual = OpenSslHostNameText.Matches(certificate, "localhost", out var line);

        Report(diagnostics, false, actual, " subjectAltName does not match hostname localhost", line);
        Assert.IsFalse(actual);
    }

    private static void Report(TestDiagnostics diagnostics, bool expected, bool actual, string? expectedLine, string? line)
    {
        diagnostics.Act("matches", actual);
        diagnostics.Act("line", line);
        diagnostics.Assert("matches", expected, actual);
        diagnostics.Assert("line", expectedLine, line);
    }

    private static X509Certificate2 CertificateWithRawDnsName(string dnsName)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        CertificateRequest request = new("CN=x", key, HashAlgorithmName.SHA256);
        byte[] name = System.Text.Encoding.ASCII.GetBytes(dnsName);
        byte[] extension = [0x30, (byte)(name.Length + 2), 0x82, (byte)name.Length, .. name];
        request.CertificateExtensions.Add(new X509Extension(new Oid("2.5.29.17"), extension, false));
        return request.CreateSelfSigned(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1));
    }

    private static X509Certificate2 Certificate(string subject, Action<SubjectAlternativeNameBuilder>? alternativeNames)
    {
        return Certificate(new X500DistinguishedName(subject), alternativeNames);
    }

    private static X509Certificate2 Certificate(X500DistinguishedName subject, Action<SubjectAlternativeNameBuilder>? alternativeNames)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        CertificateRequest request = new(subject, key, HashAlgorithmName.SHA256);
        if (alternativeNames is not null)
        {
            SubjectAlternativeNameBuilder names = new();
            alternativeNames(names);
            request.CertificateExtensions.Add(names.Build());
        }

        return request.CreateSelfSigned(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1));
    }
}
