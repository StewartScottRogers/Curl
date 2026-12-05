using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// BL-6251, BL-6422: under <c>-k</c>, a TLS 1.3 server that requires a client certificate, refuses it and
/// resets the socket ends the first read with its alert. curl 8.23.0 (Schannel), measured against a
/// PowerShell SslStream server that resets after refusing, prints the alert's status with exit 56:
/// <c>SEC_E_UNTRUSTED_ROOT</c> when a certificate was presented, <c>SEC_E_CERT_UNKNOWN</c> when none was;
/// with the server certificate verified it prints <c>Recv failure: Connection was aborted</c> (BL-6213).
/// </summary>
[TestClass]
public sealed class TlsAutoClientCertificateInsecureRefusalTextTests
{
    private static IOException SocketAbort(SocketError error) => new("read", new SocketException((int)error));

    [TestMethod]
    [DataRow(SocketError.ConnectionAborted)]
    [DataRow(SocketError.ConnectionReset)]
    public void AlertReadFailure_SchannelInsecureCertificatePresentedAndRefused_IsTheAlertStatusReadText(SocketError error)
    {
        var message = TlsFailureMessages.AlertReadFailure(
            SocketAbort(error), matchesSchannelBuild: true, presentedClientCertificate: true, serverRequestedClientCertificate: true, peerVerified: false);

        Assert.AreEqual(
            "schannel: failed to read data from server: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.",
            message);
    }

    [TestMethod]
    [DataRow(SocketError.ConnectionAborted)]
    [DataRow(SocketError.ConnectionReset)]
    public void AlertReadFailure_SchannelInsecureNoCertificatePresentedAndRefused_IsTheCertUnknownReadText(SocketError error)
    {
        var message = TlsFailureMessages.AlertReadFailure(
            SocketAbort(error), matchesSchannelBuild: true, presentedClientCertificate: false, serverRequestedClientCertificate: true, peerVerified: false);

        Assert.AreEqual(
            "schannel: failed to read data from server: SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.",
            message);
    }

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
