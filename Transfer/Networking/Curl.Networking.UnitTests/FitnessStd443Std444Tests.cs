using System.ComponentModel;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-443 (BL-6709): an IP host that matches none of the certificate's IP names has no <c>failf</c> text in curl 8.23.0's
/// Schannel build, so <c>-v</c> shows no echo of exit 60's generic text. STD-444: a fatal alert 44 the server sent is
/// <c>CRYPT_E_REVOKED</c>'s line through <see cref="System.Net.Security.SslStream" /> as it is through the hand-built
/// client. The exceptions are built here from what .NET on Windows threw (measured), so the tests run everywhere.
/// </summary>
[TestClass]
public sealed class FitnessStd443Std444Tests
{
    private const string CertificateRevoked =
        "schannel: next InitializeSecurityContext failed: CRYPT_E_REVOKED (0x80092010) - The certificate is revoked.";

    private const int IllegalMessage = unchecked((int)0x80090326);

    [TestMethod]
    public void Report_AnIpHostMatchingNoIpAlternativeName_IsNotEchoed()
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, TlsFailureMessages.SchannelIpAddressNotAmongAlternativeNames);

        var reported = TlsFailureEcho.Report(events, matchesSchannelBuild: true, failure);

        Assert.AreSame(failure, reported);
        Assert.IsFalse(reported.IsErrorMessageEchoed);
        Assert.AreEqual(0, events.Info.Count);
    }

    [TestMethod]
    public void SchannelSslConnectError_AlertCertificateRevokedBesideIllegalMessage_IsCryptERevoked()
    {
        var exception = AlertException("CertificateRevoked", new Win32Exception(IllegalMessage, "The message received was unexpected or badly formatted."));

        Assert.AreEqual(CertificateRevoked, TlsFailureMessages.SchannelSslConnectError(exception, TlsVersion.SystemDefault));
    }

    [TestMethod]
    public void SchannelSslConnectError_AlertCertificateRevokedWithNoSecurityStatus_IsCryptERevoked()
    {
        var exception = AlertException("CertificateRevoked", null);

        Assert.AreEqual(CertificateRevoked, TlsFailureMessages.SchannelSslConnectError(exception, TlsVersion.Tls12));
    }

    [TestMethod]
    public void SchannelSslConnectError_AlertCertificateRevokedUnderAnOldCeiling_IsHandshakeNotReceived()
    {
        var exception = AlertException("CertificateRevoked", new Win32Exception(IllegalMessage, "x"));

        Assert.AreEqual("schannel: failed to receive handshake, SSL/TLS connection failed", TlsFailureMessages.SchannelSslConnectError(exception, offersOnlyVersionsBelowTls12: true));
    }

    [TestMethod]
    public void SchannelSslConnectError_AlertWithNoStatusOfItsOwn_KeepsTheIllegalMessageLine()
    {
        var exception = AlertException("HandshakeFailure", new Win32Exception(IllegalMessage, "x"));

        Assert.AreEqual(TlsFailureMessages.SchannelSslConnectError(new AuthenticationException("failed", new Win32Exception(IllegalMessage, "x"))), TlsFailureMessages.SchannelSslConnectError(exception));
    }

    [TestMethod]
    public void SchannelSslConnectError_StatusOtherThanIllegalMessageBesideAnAlert_NamesTheStatus()
    {
        var exception = AlertException("CertificateRevoked", new Win32Exception(unchecked((int)0x8009030C), "The logon attempt failed"));

        StringAssert.Contains(TlsFailureMessages.SchannelSslConnectError(exception), "SEC_E_LOGON_DENIED");
    }

    [TestMethod]
    [DataRow("Authentication failed because the remote party sent a TLS alert: 'NotAnAlertName'.")]
    [DataRow("Authentication failed because the remote party sent a TLS alert: 'Unterminated")]
    [DataRow("Authentication failed, see inner exception.")]
    public void SchannelSslConnectError_AMessageNamingNoKnownAlert_IsHandshakeNotReceived(string message)
    {
        var exception = new AuthenticationException(message);

        Assert.AreEqual("schannel: failed to receive handshake, SSL/TLS connection failed", TlsFailureMessages.SchannelSslConnectError(exception));
    }

    private static AuthenticationException AlertException(string alert, Win32Exception? inner) =>
        new($"Authentication failed because the remote party sent a TLS alert: '{alert}'.", inner);
}
