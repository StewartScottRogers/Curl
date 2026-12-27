using System.Security.Authentication;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The OpenSSL build names an alert the server sent as curl 8.24.0's OpenSSL 3.5.10 does, <c>ssl/tls alert ...</c>, from both TLS clients:
/// the hand-built one, and <see cref="System.Net.Security.SslStream" /> on a computer whose OpenSSL says <c>sslv3 alert ...</c> (BL-7095, ADR-1982).
/// </summary>
[TestClass]
public sealed class OpenSslAlertWordingTests
{
    [TestMethod]
    [DataRow(TlsAlertDescription.HandshakeFailure, "0A000410", "handshake failure")]
    [DataRow(TlsAlertDescription.BadCertificate, "0A000412", "bad certificate")]
    [DataRow(TlsAlertDescription.CertificateRevoked, "0A000414", "certificate revoked")]
    public void HandshakeEndedByAnAlert_BothClientsOnAnyOpenSsl_SaySslTlsAlert(TlsAlertDescription alert, string code, string reason)
    {
        var expected = $"TLS connect error: error:{code}:SSL routines::ssl/tls alert {reason}";

        Assert.AreEqual(expected, TlsFailureMessages.OpenSslHandBuiltHandshakeFailure(new TlsHandshakeFailure(alert, null) { Origin = TlsHandshakeFailureOrigin.AlertReceived }));
        Assert.AreEqual(expected, TlsFailureMessages.OpenSslSslConnectError(HandshakeFailure($"error:{code}:SSL routines::sslv3 alert {reason}")));
        Assert.AreEqual(expected, TlsFailureMessages.OpenSslSslConnectError(HandshakeFailure($"error:{code}:SSL routines::ssl/tls alert {reason}")));
    }

    [TestMethod]
    public void ReadEndedByAnAlert_BothClientsOnAnyOpenSsl_SaySslTlsAlert()
    {
        const string Expected = "OpenSSL SSL_read: OpenSSL/3.5.5: error:0A000412:SSL routines::ssl/tls alert bad certificate, errno 0";
        var failure = new IOException("Unable to read data.", new InvalidOperationException("error:0A000412:SSL routines::sslv3 alert bad certificate"));

        Assert.AreEqual(Expected, TlsFailureMessages.OpenSslHandBuiltAlertReadFailure(TlsAlertDescription.BadCertificate));
        Assert.AreEqual(Expected, TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: false, presentedClientCertificate: true));
    }

    [TestMethod]
    public void HandshakeEndedByALaterAlert_KeepsItsOwnWords() =>
        Assert.AreEqual(
            "TLS connect error: error:0A00042E:SSL routines::tlsv1 alert protocol version",
            TlsFailureMessages.OpenSslSslConnectError(HandshakeFailure("error:0A00042E:SSL routines::tlsv1 alert protocol version")));

    private static AuthenticationException HandshakeFailure(string openSslError) =>
        new("Authentication failed, see inner exception.", new InvalidOperationException(openSslError));
}
