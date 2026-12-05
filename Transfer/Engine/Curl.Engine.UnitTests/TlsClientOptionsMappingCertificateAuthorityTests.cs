using Curl.Networking;

namespace Curl.Engine;

/// <summary>Pins <see cref="TlsClientOptionsMapping.NamesCertificateAuthority" />, which tells the LDAP handler whether <c>--cacert</c> or <c>--capath</c> is in play (BL-6393).</summary>
[TestClass]
public sealed class TlsClientOptionsMappingCertificateAuthorityTests
{
    [TestMethod]
    public void NamesCertificateAuthority_NoCaSetting_IsFalse() =>
        Assert.IsFalse(TlsClientOptionsMapping.NamesCertificateAuthority(new TlsClientOptions()));

    [TestMethod]
    public void NamesCertificateAuthority_CaFile_IsTrue() =>
        Assert.IsTrue(TlsClientOptionsMapping.NamesCertificateAuthority(new TlsClientOptions(CaCertificateFile: "ca.pem")));

    [TestMethod]
    public void NamesCertificateAuthority_CaDirectory_IsTrue() =>
        Assert.IsTrue(TlsClientOptionsMapping.NamesCertificateAuthority(new TlsClientOptions(CaCertificateDirectory: "cas")));

    [TestMethod]
    public void NamesCertificateAuthority_CaBlob_IsTrue() =>
        Assert.IsTrue(TlsClientOptionsMapping.NamesCertificateAuthority(new TlsClientOptions(CaCertificateBlob: new ReadOnlyMemory<byte>("-----BEGIN CERTIFICATE-----"u8.ToArray()))));
}
