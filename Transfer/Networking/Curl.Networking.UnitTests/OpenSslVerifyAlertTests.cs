using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Pins <see cref="OpenSslVerifyAlert" /> to OpenSSL's <c>ssl_x509err2alert</c> table, whose four measured rows are the
/// alerts curl 8.24.0's OpenSSL build sent against <c>openssl s_server</c> (STD-471, BL-6880): unknown CA (560) for
/// verify result 20, certificate expired (557) for 10, certificate revoked (556) for 23 and unsupported certificate
/// (555) for 26.
/// </summary>
[TestClass]
public sealed class OpenSslVerifyAlertTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(20L, TlsAlertDescription.UnknownCa)]
    [DataRow(10L, TlsAlertDescription.CertificateExpired)]
    [DataRow(23L, TlsAlertDescription.CertificateRevoked)]
    [DataRow(26L, TlsAlertDescription.UnsupportedCertificate)]
    [DataRow(18L, TlsAlertDescription.UnknownCa)]
    [DataRow(28L, TlsAlertDescription.BadCertificate)]
    [DataRow(7L, TlsAlertDescription.DecryptError)]
    [DataRow(1L, TlsAlertDescription.InternalError)]
    [DataRow(50L, TlsAlertDescription.HandshakeFailure)]
    [DataRow(12345L, TlsAlertDescription.CertificateUnknown)]
    public void Of_AVerifyResult_IsTheAlertOpenSslSends(long verifyResult, TlsAlertDescription expected)
    {
        var actual = OpenSslVerifyAlert.Of(verifyResult);

        TestDiagnostics.For(TestContext).Assert("alert", expected, actual);
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Of_NoVerifyResult_IsCertificateUnknown()
    {
        Assert.AreEqual(TlsAlertDescription.CertificateUnknown, OpenSslVerifyAlert.Of(null));
    }
}
