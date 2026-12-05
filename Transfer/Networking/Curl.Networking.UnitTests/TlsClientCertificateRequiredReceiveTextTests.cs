using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// STD-253: a TLS 1.3 server that requires a client certificate ends the first read with its alert.
/// With the server certificate verified the Schannel build of curl 8.23.0 prints
/// <c>Recv failure: Connection was aborted</c> (measured against <c>openssl s_server -tls1_3 -Verify 1</c>
/// with <c>--cacert</c>, with and without <c>--ssl-auto-client-cert</c>); under <c>-k</c> it keeps the
/// <c>SEC_E_ILLEGAL_MESSAGE</c> read text (STD-192).
/// That aborted text is the read of a connection the server reset before the alert was read; an alert record
/// Schannel decrypted is its status text whether or not the server certificate was verified (BL-6390, measured
/// against <c>openssl s_server -tls1_3 -Verify 1</c> again, and a server that closes gracefully after the alert).
/// </summary>
[TestClass]
public sealed class TlsClientCertificateRequiredReceiveTextTests
{
    private const string AbortedText = "Recv failure: Connection was aborted";

    private static IOException SocketAbort(SocketError error) => new("read", new SocketException((int)error));

    [TestMethod]
    [DataRow(SocketError.ConnectionAborted)]
    [DataRow(SocketError.ConnectionReset)]
    public void AlertReadFailure_SchannelPeerVerifiedCertificateRequestedNonePresented_IsRecvFailureConnectionAborted(SocketError error) =>
        Assert.AreEqual(
            AbortedText,
            TlsFailureMessages.AlertReadFailure(
                SocketAbort(error), matchesSchannelBuild: true, presentedClientCertificate: false, serverRequestedClientCertificate: true, peerVerified: true));

    [TestMethod]
    public void AlertReadFailure_SchannelPeerVerifiedIllegalMessageStatus_IsTheStatusReadTextBecauseTheAlertWasDecrypted() =>
        Assert.StartsWith(
            "schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326)",
            TlsFailureMessages.AlertReadFailure(
                new IOException("read", new System.ComponentModel.Win32Exception(unchecked((int)0x80090326))),
                matchesSchannelBuild: true,
                presentedClientCertificate: false,
                peerVerified: true));

    [TestMethod]
    public void AlertReadFailure_SchannelPeerNotVerifiedCertificateRequestedNonePresented_KeepsTheIllegalMessageReadText()
    {
        var message = TlsFailureMessages.AlertReadFailure(
            SocketAbort(SocketError.ConnectionAborted), matchesSchannelBuild: true, presentedClientCertificate: false, serverRequestedClientCertificate: true, peerVerified: false);

        Assert.IsNotNull(message);
        StringAssert.StartsWith(message, "schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326)", StringComparison.Ordinal);
    }

    [TestMethod]
    public void AlertReadFailure_SchannelPeerVerifiedNoCertificateRequested_IsNull() =>
        Assert.IsNull(TlsFailureMessages.AlertReadFailure(
            SocketAbort(SocketError.ConnectionAborted), matchesSchannelBuild: true, presentedClientCertificate: false, peerVerified: true));

    [TestMethod]
    public void AlertReadFailure_OpenSslBuildIgnoresPeerVerification()
    {
        var failure = new IOException("read", new InvalidOperationException("alert"));

        Assert.AreEqual(
            TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: false, presentedClientCertificate: false),
            TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: false, presentedClientCertificate: false, peerVerified: true));
    }

    [TestMethod]
    public void SchannelHandBuiltAlertReadFailure_PeerVerified_IsRecvFailureConnectionAborted() =>
        Assert.AreEqual(AbortedText, TlsFailureMessages.SchannelHandBuiltAlertReadFailure(peerVerified: true));
}
