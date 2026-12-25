using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Dane.Tlsa;

/// <summary>
/// <see cref="ServerCertificateNames" /> against RFC 6125 sections 6.4.1 to 6.4.4, which RFC 7671 section 5.2 has a client
/// apply to the certificate below a trust anchor record's anchor (BL-7242, ADR-1837).
/// </summary>
[TestClass]
public sealed class ServerCertificateNamesTests
{
    [TestMethod]
    [DataRow("www.example.test", "www.example.test", true)]
    [DataRow("WWW.Example.Test", "www.example.test", true)]
    [DataRow("www.example.test", "www.example.test.", true)]
    [DataRow("other.example.test", "www.example.test", false)]
    [DataRow("*.example.test", "www.example.test", true)]
    [DataRow("*.example.test", "example.test", false)]
    [DataRow("*.example.test", "a.www.example.test", false)]
    [DataRow("w*.example.test", "www.example.test", false)]
    public void Include_ADnsName_IsComparedAsRfc6125Says(string certificateName, string serverName, bool expected) =>
        Assert.AreEqual(expected, ServerCertificateNames.Include(Certify("CN=x", DnsNames(certificateName)), serverName));

    [TestMethod]
    public void Include_TheCommonName_CountsOnlyWithoutADnsName()
    {
        Assert.IsTrue(ServerCertificateNames.Include(Certify("CN=www.example.test"), "www.example.test"));
        Assert.IsFalse(ServerCertificateNames.Include(Certify("CN=www.example.test", DnsNames("other.example.test")), "www.example.test"));
    }

    [TestMethod]
    public void Include_ANameOrCertificateThatDoesNotRead_IsAMismatch()
    {
        Assert.IsFalse(ServerCertificateNames.Include(Certify("CN=www.example.test"), "not a host"));
        Assert.IsFalse(ServerCertificateNames.Include([1, 2, 3], "www.example.test"));
        Assert.IsFalse(ServerCertificateNames.Include(Certify("CN=www.example.test", new X509Extension("2.5.29.17", [0x30, 0x05], false)), "www.example.test"));
    }

    private static X509Extension DnsNames(string name)
    {
        SubjectAlternativeNameBuilder names = new();
        names.AddDnsName(name);
        return names.Build();
    }

    private static byte[] Certify(string subject, params X509Extension[] extensions)
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        foreach (X509Extension extension in extensions)
        {
            request.CertificateExtensions.Add(extension);
        }

        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.RawData;
    }
}
