using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// STD-409 (BL-6639): the Schannel build's <c>-v</c> host-name lines print one <c>did not match</c>
/// line per certificate name ahead of the matched one, <c>matched cert's IP address!</c> for an IP
/// host, and the <c>did not match</c> lines before a name-only refusal; measured with System32
/// curl 8.23.0 against a certificate with SAN <c>a.example, *.b.example, localhost, 127.0.0.1</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd409Tests
{
    private static X509Certificate2 Certificate(string commonName, params string[] dnsNames)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={commonName}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (dnsNames.Length > 0)
        {
            var names = new SubjectAlternativeNameBuilder();
            foreach (var name in dnsNames)
            {
                names.AddDnsName(name);
            }

            names.AddIpAddress(System.Net.IPAddress.Loopback);
            request.CertificateExtensions.Add(names.Build());
        }

        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }

    private static TlsHandshakeEvent Handshake(X509Certificate2? certificate, string host) => new()
    {
        ProtocolVersion = SslProtocols.Tls12,
        CipherSuite = null,
        NegotiatedApplicationProtocol = null,
        OfferedApplicationProtocols = ["http/1.1"],
        ServerCertificate = certificate,
        CertificateVerified = true,
        VerifiedHostName = host,
    };

    private static string[] HostLines(X509Certificate2? certificate, string host) =>
        [.. SchannelVerificationText.HostNameLines(Handshake(certificate, host))];

    [TestMethod]
    public void HostNameLines_HostIsTheThirdName_NamesTheTwoBeforeItAsNotMatching()
    {
        using var certificate = Certificate("cn.example", "a.example", "*.b.example", "localhost");

        CollectionAssert.AreEqual(
            new[]
            {
                "schannel: connection hostname (localhost) did not match against certificate name (a.example)",
                "schannel: connection hostname (localhost) did not match against certificate name (*.b.example)",
                "schannel: connection hostname (localhost) validated against certificate name (localhost)",
            },
            HostLines(certificate, "localhost"));
    }

    [TestMethod]
    public void HostNameLines_HostMatchesAWildcardName_NamesTheWildcardAsValidated()
    {
        using var certificate = Certificate("cn.example", "a.example", "*.b.example", "localhost");

        CollectionAssert.AreEqual(
            new[]
            {
                "schannel: connection hostname (x.b.example) did not match against certificate name (a.example)",
                "schannel: connection hostname (x.b.example) validated against certificate name (*.b.example)",
            },
            HostLines(certificate, "x.b.example"));
    }

    [TestMethod]
    public void HostNameLines_IpAddressHost_SaysItMatchedTheCertificatesIpAddress()
    {
        using var certificate = Certificate("cn.example", "a.example");

        CollectionAssert.AreEqual(
            new[] { "schannel: connection hostname (127.0.0.1) matched cert's IP address!" },
            HostLines(certificate, "127.0.0.1"));
    }

    [TestMethod]
    public void HostNameLines_CertificateWithoutDnsNames_ValidatesAgainstTheCommonName()
    {
        using var certificate = Certificate("only.example");

        CollectionAssert.AreEqual(
            new[] { "schannel: connection hostname (only.example) validated against certificate name (only.example)" },
            HostLines(certificate, "only.example"));
    }

    [TestMethod]
    public void HostNameLines_NoNameMatchesInOurCheck_NamesTheFirstNameAsValidated()
    {
        using var certificate = Certificate("cn.example", "*.com", "bare");

        CollectionAssert.AreEqual(
            new[] { "schannel: connection hostname (x.com) validated against certificate name (*.com)" },
            HostLines(certificate, "x.com"));
    }

    [TestMethod]
    public void HostNameLines_TrailingDotsAndCase_AreIgnored()
    {
        using var certificate = Certificate("cn.example", "Host.Example.");

        CollectionAssert.AreEqual(
            new[] { "schannel: connection hostname (host.example.) validated against certificate name (Host.Example.)" },
            HostLines(certificate, "host.example."));
    }

    [TestMethod]
    public void HostNameLines_HostWithAnEmptyLeftMostLabel_DoesNotMatchTheWildcardAndNamesTheFirstName()
    {
        using var certificate = Certificate("cn.example", "*.b.example");

        CollectionAssert.AreEqual(
            new[] { "schannel: connection hostname (.b.example) validated against certificate name (*.b.example)" },
            HostLines(certificate, ".b.example"));
    }

    [TestMethod]
    public void Lines_FailedNameOnlyRefusal_PrintsADidNotMatchLinePerName()
    {
        using var certificate = Certificate("cn.example", "a.example", "*.b.example", "localhost");
        var handshake = Handshake(certificate, "cn.example") with
        {
            Failed = true,
            HostNameMismatched = true,
            CaCertificateFile = "root.pem",
            CaCertificateCount = 1,
        };

        CollectionAssert.AreEqual(
            new[]
            {
                "schannel: added 1 certificate(s) from CA file 'root.pem'",
                "schannel: connection hostname (cn.example) did not match against certificate name (a.example)",
                "schannel: connection hostname (cn.example) did not match against certificate name (*.b.example)",
                "schannel: connection hostname (cn.example) did not match against certificate name (localhost)",
            },
            SchannelVerificationText.Lines(handshake).ToArray());
    }

    [TestMethod]
    public void Lines_FailedChainRefusal_PrintsNoDidNotMatchLine()
    {
        using var certificate = Certificate("cn.example", "a.example");

        Assert.IsEmpty(SchannelVerificationText.Lines(Handshake(certificate, "cn.example") with { Failed = true }));
    }

    [TestMethod]
    public void Lines_FailedNameOnlyRefusalForAnIpAddress_PrintsNoDidNotMatchLine()
    {
        using var certificate = Certificate("cn.example", "a.example");

        CollectionAssert.AreEqual(new[] { "schannel: added 1 certificate(s) from CA file 'root.pem'" }, SchannelVerificationText.Lines(Handshake(certificate, "127.0.0.2") with { Failed = true, HostNameMismatched = true, CaCertificateFile = "root.pem", CaCertificateCount = 1 }).ToArray());
    }

    [TestMethod]
    public void Lines_FailedNameOnlyRefusalWithoutAHostName_PrintsNoDidNotMatchLine() =>
        Assert.IsEmpty(SchannelVerificationText.Lines(Handshake(null, "x") with { Failed = true, HostNameMismatched = true, CaCertificateFile = "root.pem", VerifiedHostName = null }));

    [TestMethod]
    public void Lines_FailedNameOnlyRefusalWithoutACertificate_PrintsNoDidNotMatchLine() =>
        CollectionAssert.AreEqual(new[] { "schannel: added 1 certificate(s) from CA file 'root.pem'" }, SchannelVerificationText.Lines(Handshake(null, "x") with { Failed = true, HostNameMismatched = true, CaCertificateFile = "root.pem", CaCertificateCount = 1 }).ToArray());

    [TestMethod]
    public void HostNameLines_CertificateWithNoNameAtAll_ValidatesAgainstTheHost()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(new X500DistinguishedName(string.Empty), key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        CollectionAssert.AreEqual(
            new[] { "schannel: connection hostname (h.example) validated against certificate name (h.example)" },
            HostLines(certificate, "h.example"));
    }

    [TestMethod]
    public void Lines_FailedNameOnlyRefusalWithoutACaFile_PrintsNoDidNotMatchLine()
    {
        using var certificate = Certificate("cn.example", "a.example");

        Assert.IsEmpty(SchannelVerificationText.Lines(Handshake(certificate, "cn.example") with { Failed = true, HostNameMismatched = true }));
    }
}
