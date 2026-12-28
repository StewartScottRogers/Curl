using System.Net.Security;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// <see cref="OfferedSecurityLevel" />: the highest <c>@SECLEVEL=</c> each suite, group and scheme is offered at, measured
/// with curl 8.24.0 on OpenSSL 4.1.1 (BL-7075, ADR-1783).
/// </summary>
[TestClass]
public sealed class OfferedSecurityLevelTests
{
    [TestMethod]
    [DataRow(TlsCipherSuite.TLS_RSA_WITH_AES_256_GCM_SHA384, 2)]
    [DataRow(TlsCipherSuite.TLS_ECDHE_RSA_WITH_3DES_EDE_CBC_SHA, 2)]
    [DataRow(TlsCipherSuite.TLS_AES_128_GCM_SHA256, 3)]
    [DataRow(TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256, 3)]
    [DataRow(TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA, 3)]
    [DataRow(TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA384, 5)]
    [DataRow(TlsCipherSuite.TLS_DHE_RSA_WITH_AES_256_CBC_SHA256, 5)]
    [DataRow(TlsCipherSuite.TLS_ECDHE_RSA_WITH_CHACHA20_POLY1305_SHA256, 5)]
    [DataRow(TlsCipherSuite.TLS_AES_256_GCM_SHA384, 5)]
    [DataRow(TlsCipherSuite.TLS_CHACHA20_POLY1305_SHA256, 5)]
    [DataRow(TlsCipherSuite.TLS_AES_128_CCM_8_SHA256, 0)]
    [DataRow(TlsCipherSuite.TLS_RSA_WITH_AES_128_CCM_8, 0)]
    [DataRow(TlsCipherSuite.TLS_RSA_WITH_NULL_SHA, 0)]
    [DataRow(TlsCipherSuite.TLS_DH_anon_WITH_AES_128_CBC_SHA, 0)]
    public void OfSuite_EachKindOfSuite_IsTheMeasuredLevel(TlsCipherSuite suite, int level) => Assert.AreEqual(level, OfferedSecurityLevel.OfSuite((ushort)suite));

    [TestMethod]
    [DataRow(TlsNamedGroup.Ffdhe2048, 2)]
    [DataRow(TlsNamedGroup.X25519, 3)]
    [DataRow(TlsNamedGroup.Ffdhe6144, 3)]
    [DataRow(TlsNamedGroup.Secp384r1, 4)]
    [DataRow(TlsNamedGroup.X25519MlKem768, 4)]
    [DataRow(TlsNamedGroup.Secp521r1, 5)]
    [DataRow((ushort)0x9999, 0)]
    public void OfGroup_EachStrength_IsTheMeasuredLevel(ushort group, int level) => Assert.AreEqual(level, OfferedSecurityLevel.OfGroup(group));

    [TestMethod]
    [DataRow(TlsSignatureScheme.RsaPkcs1Sha1, 0)]
    [DataRow(TlsSignatureScheme.EcdsaSha224, 2)]
    [DataRow(TlsSignatureScheme.Ed25519, 3)]
    [DataRow(TlsSignatureScheme.Ed448, 4)]
    [DataRow(TlsSignatureScheme.MlDsa87, 5)]
    public void OfSignatureScheme_EachStrength_IsTheMeasuredLevel(ushort scheme, int level) => Assert.AreEqual(level, OfferedSecurityLevel.OfSignatureScheme(scheme));

    [TestMethod]
    [DataRow(0, 1024)]
    [DataRow(1, 1024)]
    [DataRow(2, 2048)]
    [DataRow(3, 3072)]
    [DataRow(4, 7680)]
    [DataRow(5, 15360)]
    public void MinimumDhPrimeBits_EachLevel_IsTheMeasuredLength(int level, int bits) => Assert.AreEqual(bits, OfferedSecurityLevel.MinimumDhPrimeBits(level));
}
