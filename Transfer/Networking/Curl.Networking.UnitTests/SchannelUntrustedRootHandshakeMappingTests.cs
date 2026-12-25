using System.ComponentModel;
using System.Security.Authentication;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A security status Schannel returns from the handshake, as curl 8.23.0's
/// <c>schannel_error</c> maps it: SEC_E_UNTRUSTED_ROOT and SEC_E_WRONG_PRINCIPAL are
/// peer-verification failures (exit 60) with their own lines, every other status is exit 35
/// with the <c>next InitializeSecurityContext failed</c> line (STD-282, BL-6386).
/// </summary>
[TestClass]
public sealed class SchannelUntrustedRootHandshakeMappingTests
{
    private static AuthenticationException Status(int status, string text) =>
        new("Authentication failed, see inner exception.", new Win32Exception(status, text));

    [TestMethod]
    public void SchannelSslConnectError_UntrustedRootStatus_IsTheMeasuredExit60Line()
    {
        var exception = Status(unchecked((int)0x80090325), "The certificate chain was issued by an authority that is not trusted.");

        var message = TlsFailureMessages.SchannelSslConnectError(exception, TlsVersion.Tls13);

        Assert.AreEqual(
            "schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.",
            message);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, TlsFailureMessages.SchannelSslConnectExitCode(exception, TlsVersion.Tls13));
        Assert.AreEqual(60, (int)CurlExitCode.PeerFailedVerification);
    }

    [TestMethod]
    public void SchannelSslConnectExitCode_UntrustedRootStatus_IsPeerFailedVerification()
    {
        var exception = Status(unchecked((int)0x80090325), "The certificate chain was issued by an authority that is not trusted.");

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, TlsFailureMessages.SchannelSslConnectExitCode(exception, TlsVersion.Tls13));
    }

    [TestMethod]
    public void SchannelSslConnectError_WrongPrincipalStatus_IsTheSniOrCertificateCheckLine()
    {
        var exception = Status(unchecked((int)0x80090322), "The target principal name is incorrect.");

        var message = TlsFailureMessages.SchannelSslConnectError(exception, TlsVersion.Tls13);

        Assert.AreEqual(
            "schannel: SNI or certificate check failed: SEC_E_WRONG_PRINCIPAL (0x80090322) - The target principal name is incorrect.",
            message);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, TlsFailureMessages.SchannelSslConnectExitCode(exception, TlsVersion.Tls13));
    }

    [TestMethod]
    public void SchannelSslConnectExitCode_CertificateExpiredStatus_StaysSslConnectError()
    {
        var exception = Status(unchecked((int)0x80090328), "The received certificate has expired.");

        Assert.AreEqual(CurlExitCode.SslConnectError, TlsFailureMessages.SchannelSslConnectExitCode(exception, TlsVersion.Tls13));
        Assert.AreEqual(
            "schannel: next InitializeSecurityContext failed: SEC_E_CERT_EXPIRED (0x80090328) - The received certificate has expired.",
            TlsFailureMessages.SchannelSslConnectError(exception, TlsVersion.Tls13));
    }

    [TestMethod]
    public void SchannelSslConnectExitCode_UntrustedRootUnderACeilingBelowTls12_StaysSslConnectError()
    {
        var exception = Status(unchecked((int)0x80090325), "The certificate chain was issued by an authority that is not trusted.");

        Assert.AreEqual(CurlExitCode.SslConnectError, TlsFailureMessages.SchannelSslConnectExitCode(exception, TlsVersion.Tls11));
    }
}
