using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// BL-6251: under <c>-k</c> with <c>--ssl-auto-client-cert</c>, a TLS 1.3 server that requires a client
/// certificate and refuses it ends the first read with its alert. curl 8.23.0 (Schannel), measured against
/// <c>openssl s_server -tls1_3 -Verify 1 -verify_return_error</c>, prints the <c>SEC_E_ILLEGAL_MESSAGE</c>
/// read text with exit 56, whether or not a certificate was presented; with the server certificate verified
/// it prints <c>Recv failure: Connection was aborted</c> (BL-6213).
/// </summary>
[TestClass]
public sealed class TlsAutoClientCertificateInsecureRefusalTextTests
{
    private const string IllegalMessageReadText = "schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326)";

    private static IOException SocketAbort(SocketError error) => new("read", new SocketException((int)error));

    [TestMethod]
    [DataRow(SocketError.ConnectionAborted)]
    [DataRow(SocketError.ConnectionReset)]
    public void AlertReadFailure_SchannelInsecureCertificatePresentedAndRefused_IsTheIllegalMessageReadText(SocketError error)
    {
        var message = TlsFailureMessages.AlertReadFailure(
            SocketAbort(error), matchesSchannelBuild: true, presentedClientCertificate: true, serverRequestedClientCertificate: true, peerVerified: false);

        Assert.IsNotNull(message);
        StringAssert.StartsWith(message, IllegalMessageReadText, StringComparison.Ordinal);
    }

    [TestMethod]
    public void AlertReadFailure_SchannelVerifiedCertificatePresentedAndRefused_IsNotTheIllegalMessageReadText() =>
        Assert.IsNull(TlsFailureMessages.AlertReadFailure(
            SocketAbort(SocketError.ConnectionAborted), matchesSchannelBuild: true, presentedClientCertificate: true, serverRequestedClientCertificate: true, peerVerified: true));

    [TestMethod]
    public void AlertReadFailure_SchannelInsecureCertificatePresentedNoneRequested_IsNull() =>
        Assert.IsNull(TlsFailureMessages.AlertReadFailure(
            SocketAbort(SocketError.ConnectionAborted), matchesSchannelBuild: true, presentedClientCertificate: true, serverRequestedClientCertificate: false, peerVerified: false));
}
