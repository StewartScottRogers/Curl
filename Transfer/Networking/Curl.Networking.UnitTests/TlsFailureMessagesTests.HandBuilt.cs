using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Pins the exit 35 text for a hand-built handshake's failure in both builds (ADR-0140,
/// "Failures and text"): Schannel's two measured lines, and OpenSSL's error string for each
/// alert, with <c>reason(N)</c> for one OpenSSL has no string for.
/// </summary>
public sealed partial class TlsFailureMessagesTests
{
    private const string SchannelHandshakeNotReceived = "schannel: failed to receive handshake, SSL/TLS connection failed";

    private const string SchannelFatalAlertReceived =
        "schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";

    private const string SchannelUnsupportedFunction =
        "schannel: next InitializeSecurityContext failed: SEC_E_UNSUPPORTED_FUNCTION (0x80090302) - The function requested is not supported";

    // Measured with curl 8.22.0 Schannel against openssl s_server's protocol_version alert (ADR-0987).
    // The TLS 1.0 minimum with a ceiling of 1.2 or above is SEC_E_ILLEGAL_MESSAGE (STD-371, curl 8.23.0).
    [TestMethod]
    [DataRow(TlsHandshakeFailureOrigin.TransportClosed, TlsVersion.SystemDefault, TlsVersion.SystemDefault, SchannelHandshakeNotReceived)]
    [DataRow(TlsHandshakeFailureOrigin.TransportClosed, TlsVersion.SystemDefault, TlsVersion.Tls10, SchannelHandshakeNotReceived)]
    [DataRow(TlsHandshakeFailureOrigin.TransportClosed, TlsVersion.Tls10, TlsVersion.Tls11, SchannelHandshakeNotReceived)]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsVersion.SystemDefault, TlsVersion.Tls10, SchannelUnsupportedFunction)]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsVersion.SystemDefault, TlsVersion.Tls11, SchannelUnsupportedFunction)]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsVersion.Tls10, TlsVersion.Tls10, SchannelUnsupportedFunction)]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsVersion.Tls11, TlsVersion.Tls11, SchannelUnsupportedFunction)]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsVersion.Tls10, TlsVersion.Tls11, SchannelFatalAlertReceived)]
    [DataRow(TlsHandshakeFailureOrigin.AlertSent, TlsVersion.SystemDefault, TlsVersion.Tls10, SchannelHandshakeNotReceived)]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsVersion.SystemDefault, TlsVersion.SystemDefault, SchannelUnsupportedFunction)]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsVersion.Tls10, TlsVersion.Tls12, SchannelFatalAlertReceived)]
    [DataRow(TlsHandshakeFailureOrigin.AlertSent, TlsVersion.SystemDefault, TlsVersion.Tls13, SchannelFatalAlertReceived)]
    public void SchannelHandBuiltHandshakeFailure_IsTheLineSchannelsCurlPrints(
        TlsHandshakeFailureOrigin origin,
        TlsVersion minimumVersion,
        TlsVersion maximumVersion,
        string expected)
    {
        var failure = new TlsHandshakeFailure(TlsAlertDescription.ProtocolVersion, null) { Origin = origin };

        Diagnostics.Arrange("origin, minimumVersion, maximumVersion", $"{origin}, {minimumVersion}, {maximumVersion}");

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, minimumVersion, maximumVersion);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", expected, message);

        Assert.AreEqual(expected, message);
    }

    [TestMethod]
    [DataRow(TlsHandshakeFailureOrigin.TransportClosed, TlsAlertDescription.CloseNotify, "TLS connect error: error:0A000126:SSL routines::unexpected eof while reading")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.HandshakeFailure, "TLS connect error: error:0A000410:SSL routines::ssl/tls alert handshake failure")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.ProtocolVersion, "TLS connect error: error:0A00042E:SSL routines::tlsv1 alert protocol version")]
    [DataRow(TlsHandshakeFailureOrigin.AlertSent, TlsAlertDescription.ProtocolVersion, "TLS connect error: error:0A000102:SSL routines::unsupported protocol")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.DecodeError, "TLS connect error: error:0A00041A:SSL routines::tlsv1 alert decode error")]
    [DataRow(TlsHandshakeFailureOrigin.AlertSent, TlsAlertDescription.DecodeError, "TLS connect error: error:0A00009F:SSL routines::length mismatch")]
    [DataRow(TlsHandshakeFailureOrigin.AlertSent, TlsAlertDescription.HandshakeFailure, "TLS connect error: error:0A000410:SSL routines::ssl/tls alert handshake failure")]
    [DataRow(TlsHandshakeFailureOrigin.AlertSent, TlsAlertDescription.UnexpectedMessage, "TLS connect error: error:0A0000F4:SSL routines::unexpected message")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.UnexpectedMessage, "TLS connect error: error:0A0003F2:SSL routines::ssl/tls alert unexpected message")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.BadRecordMac, "TLS connect error: error:0A0003FC:SSL routines::ssl/tls alert bad record mac")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.UnsupportedCertificate, "TLS connect error: error:0A000413:SSL routines::ssl/tls alert unsupported certificate")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.CertificateRevoked, "TLS connect error: error:0A000414:SSL routines::ssl/tls alert certificate revoked")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.CertificateUnknown, "TLS connect error: error:0A000416:SSL routines::ssl/tls alert certificate unknown")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.IllegalParameter, "TLS connect error: error:0A000417:SSL routines::ssl/tls alert illegal parameter")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.UnknownPskIdentity, "TLS connect error: error:0A00045B:SSL routines::tlsv1 alert unknown psk identity")]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.EchRequired, "TLS connect error: error:0A000461:SSL routines::reason(1121)")]
    public void OpenSslHandBuiltHandshakeFailure_IsOpenSslsErrorStringForTheFailure(
        TlsHandshakeFailureOrigin origin,
        TlsAlertDescription alert,
        string expected)
    {
        var failure = new TlsHandshakeFailure(alert, null) { Origin = origin };

        Diagnostics.Arrange("origin, alert", $"{origin}, {alert}");

        var message = TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(failure);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", expected, message);

        Assert.AreEqual(expected, TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(failure));
    }

    // An HTTP reply on a TLS port names no TLS record; the OpenSSL build words it, with or without -v, as a wrong version number,
    // not as the unexpected_message alert the client answers it with (STD-434, BL-6911).
    [TestMethod]
    [DataRow(TlsAlertDescription.UnexpectedMessage)]
    [DataRow(TlsAlertDescription.ProtocolVersion)]
    public void OpenSslHandBuiltHandshakeFailure_ARecordOfAnotherMajorVersion_IsAWrongVersionNumber(TlsAlertDescription alert)
    {
        var failure = new TlsHandshakeFailure(alert, null) { ReceivedMalformedRecord = true, ReceivedRecordOfAnotherMajorVersion = true };

        var message = TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(failure);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", "TLS connect error: error:0A00010B:SSL routines::wrong version number", message);

        Assert.AreEqual("TLS connect error: error:0A00010B:SSL routines::wrong version number", message);
    }

    // BL-7075, ADR-1783: measured with curl 8.24.0 on OpenSSL 4.1.1.
    [TestMethod]
    public void OpenSslHandBuiltHandshakeFailure_AMessageOrCertificateOfTheWrongLength_NamesIt()
    {
        Assert.AreEqual(
            "TLS connect error: error:0A000098:SSL routines::excessive message size",
            TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(new TlsHandshakeFailure(TlsAlertDescription.IllegalParameter, null) { MessageRefusedByHeader = true }));
        Assert.AreEqual(
            "TLS connect error: error:0A0000F4:SSL routines::unexpected message",
            TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(new TlsHandshakeFailure(TlsAlertDescription.UnexpectedMessage, null) { MessageRefusedByHeader = true }));
        Assert.AreEqual(
            "TLS connect error: error:0A000087:SSL routines::cert length mismatch",
            TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(new TlsHandshakeFailure(TlsAlertDescription.DecodeError, null) { CertificateLengthMismatched = true }));
    }

    [TestMethod]
    public void OpenSslHandBuiltHandshakeFailure_ADhePrimeBelowTheSecurityLevel_IsDhKeyTooSmall() =>
        Assert.AreEqual(
            "TLS connect error: error:0A00018A:SSL routines::dh key too small",
            TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(new TlsHandshakeFailure(TlsAlertDescription.HandshakeFailure, null) { DhePrimeTooSmall = true }));

    // BL-7258, ADR-1889: measured with curl 8.24.0 on OpenSSL 3.5.10 and 4.1.1.
    [TestMethod]
    public void OpenSslHandBuiltHandshakeFailure_AClientKeyThatRequiresALongerSalt_IsPssSaltlenTooSmall() =>
        Assert.AreEqual(
            "TLS connect error: error:1C8000AC:Provider routines::pss saltlen too small",
            TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(new TlsHandshakeFailure(TlsAlertDescription.InternalError, null) { ClientKeyRequiresLongerSalt = true }));

    // BL-6971: only a certificate_expired alert the server sent is exit 60; one the client sent, or any other alert, is exit 35.
    [TestMethod]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.CertificateExpired, CurlExitCode.PeerFailedVerification)]
    [DataRow(TlsHandshakeFailureOrigin.AlertSent, TlsAlertDescription.CertificateExpired, CurlExitCode.SslConnectError)]
    [DataRow(TlsHandshakeFailureOrigin.AlertReceived, TlsAlertDescription.UnknownCa, CurlExitCode.SslConnectError)]
    public void OpenSslHandBuiltHandshakeExitCode_IsSixtyOnlyForAServersCertificateExpiredAlert(TlsHandshakeFailureOrigin origin, TlsAlertDescription alert, CurlExitCode expected)
    {
        var failure = new TlsHandshakeFailure(alert, null) { Origin = origin };

        var exitCode = TlsFailureMessages.OpenSslHandBuiltHandshakeExitCode(failure);

        Diagnostics.Assert("exit code", expected, exitCode);
        Assert.AreEqual(expected, exitCode);
    }
}
