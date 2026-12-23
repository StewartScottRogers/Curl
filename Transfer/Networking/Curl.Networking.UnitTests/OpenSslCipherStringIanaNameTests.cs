using System.Net.Security;

namespace Curl.Networking;

/// <summary>
/// <see cref="OpenSslCipherString" />: an IANA suite name is read as any other word of the list, so a command or another
/// alias may follow it, as OpenSSL 4.1.1 reads it under curl 8.24.0 (BL-7075, ADR-1783).
/// </summary>
[TestClass]
public sealed class OpenSslCipherStringIanaNameTests
{
    private const string Name = "TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384";

    [TestMethod]
    [DataRow(Name + "@SECLEVEL=1", 1)]
    [DataRow(Name + "@SECLEVEL=2@SECLEVEL=3", 2)]
    [DataRow(Name + "@STRENGTH", 2)]
    [DataRow(Name + "+aRSA", 2)]
    [DataRow("aRSA+" + Name, 2)]
    [DataRow(Name + "@SECLEVEL=1:FOO", 1)]
    [DataRow(Name + ":@SECLEVEL=0", 0)]
    public void Expand_AWordOrCommandAfterAnIanaName_IsRead(string value, int securityLevel)
    {
        CollectionAssert.AreEqual(new[] { TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384 }, OpenSslCipherString.Expand(value)?.ToArray());
        Assert.AreEqual(securityLevel, OpenSslSecurityLevel.Of(new TlsClientOptions(Ciphers: value)));
    }

    [TestMethod]
    [DataRow(Name + "@SECLEVEL=9")]
    [DataRow(Name + "@FOO")]
    [DataRow(Name + "@")]
    [DataRow(Name + "+aECDSA")]
    [DataRow(Name + "-SHA")]
    [DataRow("TLS_AES_256_GCM_SHA384@SECLEVEL=1")]
    [DataRow("TLS_FOO@SECLEVEL=1")]
    [DataRow("!" + Name)]
    public void Expand_AnIanaNameCurlRefuses_SelectsNoSuite(string value) => Assert.AreEqual(0, OpenSslCipherString.Expand(value)?.Count ?? 0, "null and an empty list are both exit 59");
}
