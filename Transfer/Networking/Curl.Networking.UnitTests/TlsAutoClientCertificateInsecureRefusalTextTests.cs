using System.ComponentModel;
using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// BL-6251, BL-6422, BL-6440: under <c>-k</c>, a TLS 1.3 server that requires a client certificate, refuses it
/// and resets the socket ends the first read with its alert. curl 8.23.0 (Schannel) reads that alert and prints
/// its status with exit 56: against a PowerShell SslStream server <c>SEC_E_UNTRUSTED_ROOT</c> when a certificate
/// was presented and <c>SEC_E_CERT_UNKNOWN</c> when none was, against an OpenSSL server
/// <c>SEC_E_ILLEGAL_MESSAGE</c> either way. Curl's read-ahead reads the alert too, so the text is the status
/// Schannel decrypted; a read that saw only the socket end, the alert unread, is the aborted receive.
/// </summary>
[TestClass]
public sealed class TlsAutoClientCertificateInsecureRefusalTextTests
{
    private static IOException SocketAbort(SocketError error) => new("read", new SocketException((int)error));

    [TestMethod]
    [DataRow(true, SocketError.ConnectionAborted)]
    [DataRow(true, SocketError.ConnectionReset)]
    [DataRow(false, SocketError.ConnectionAborted)]
    [DataRow(false, SocketError.ConnectionReset)]
    public void AlertReadFailure_SchannelInsecureRefusedAlertUnread_IsTheAbortedReceive(bool presentedClientCertificate, SocketError error)
    {
        var message = TlsFailureMessages.AlertReadFailure(
            SocketAbort(error), matchesSchannelBuild: true, presentedClientCertificate, serverRequestedClientCertificate: true, peerVerified: false);

        Assert.AreEqual("Recv failure: Connection was aborted", message);
    }

    [TestMethod]
    [DataRow(unchecked((int)0x80090325), "schannel: failed to read data from server: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.")]
    [DataRow(unchecked((int)0x80090327), "schannel: failed to read data from server: SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.")]
    public void AlertReadFailure_SchannelInsecureRefusedAlertRead_IsTheAlertStatusReadText(int status, string expected)
    {
        var failure = new IOException("read", new Win32Exception(status, StatusMessage(status)));

        var message = TlsFailureMessages.AlertReadFailure(
            failure, matchesSchannelBuild: true, presentedClientCertificate: true, serverRequestedClientCertificate: true, peerVerified: false);

        Assert.AreEqual(expected, message);
    }

    // The system's text for each status, as Windows words it, so the test holds on every platform.
    private static string StatusMessage(int status) => status == unchecked((int)0x80090325)
        ? "The certificate chain was issued by an authority that is not trusted."
        : "An unknown error occurred while processing the certificate.";

    [TestMethod]
    public void AlertReadFailure_SchannelInsecureRefusedInsideATlsTunnel_StaysTheAbortedReceive() =>
        Assert.AreEqual(
            "Recv failure: Connection was aborted",
            TlsFailureMessages.AlertReadFailure(
                SocketAbort(SocketError.ConnectionAborted), matchesSchannelBuild: true, presentedClientCertificate: false, insideTlsTunnel: true, serverRequestedClientCertificate: true, peerVerified: false));

    [TestMethod]
    public void AlertReadFailure_SchannelVerifiedCertificatePresentedAndRefused_IsNotTheIllegalMessageReadText() =>
        Assert.IsNull(TlsFailureMessages.AlertReadFailure(
            SocketAbort(SocketError.ConnectionAborted), matchesSchannelBuild: true, presentedClientCertificate: true, serverRequestedClientCertificate: true, peerVerified: true));

    [TestMethod]
    public void AlertReadFailure_SchannelInsecureCertificatePresentedNoneRequested_IsNull() =>
        Assert.IsNull(TlsFailureMessages.AlertReadFailure(
            SocketAbort(SocketError.ConnectionAborted), matchesSchannelBuild: true, presentedClientCertificate: true, serverRequestedClientCertificate: false, peerVerified: false));
}
