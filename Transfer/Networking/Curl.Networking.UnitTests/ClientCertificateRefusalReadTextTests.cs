using System.ComponentModel;
using System.Net.Sockets;

namespace Curl.Networking;

/// <summary>
/// Pins that the Schannel build's exit 56 text for a read a server's client-certificate refusal ended
/// follows what the read delivered (STD-253, BL-6390): an alert record Schannel decrypted is its security
/// status, as curl 8.23.0's <c>schannel_recv</c> prints it (a server that sends the alert and closes
/// gracefully), while a connection the server reset before the alert was read is the aborted receive.
/// </summary>
[TestClass]
public sealed class ClientCertificateRefusalReadTextTests
{
    private const string ReadPrefix = "schannel: failed to read data from server: ";

    private const string IllegalMessage =
        ReadPrefix + "SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AlertReadFailure_SchannelIllegalMessageStatus_IsTheStatusTextWhetherOrNotThePeerWasVerified(bool peerVerified)
    {
        var failure = new IOException("read failed", new Win32Exception(unchecked((int)0x80090326)));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false, serverRequestedClientCertificate: true, peerVerified: peerVerified);

        Assert.AreEqual(IllegalMessage, message);
    }

    [TestMethod]
    public void AlertReadFailure_SchannelDecryptFailureStatus_IsTheIllegalMessageText()
    {
        var failure = new IOException("read failed", new Win32Exception(unchecked((int)0x80090330)));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false, peerVerified: true);

        Assert.AreEqual(IllegalMessage, message);
    }

    [TestMethod]
    [DataRow(unchecked((int)0x80090327), "SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.")]
    [DataRow(unchecked((int)0x80090325), "SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.")]
    public void AlertReadFailure_SchannelOtherSecurityStatus_NamesTheStatusAndItsSystemText(int status, string expectedTail)
    {
        var failure = new IOException("read failed", new Win32Exception(status, expectedTail[(expectedTail.IndexOf(" - ", StringComparison.Ordinal) + 3)..]));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: true, peerVerified: true);

        Assert.AreEqual(ReadPrefix + expectedTail, message);
    }

    [TestMethod]
    public void AlertReadFailure_SchannelUnnamedSecurityStatus_IsUnknownError()
    {
        var failure = new IOException("read failed", new Win32Exception(unchecked((int)0x80091234), "text"));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false);

        Assert.AreEqual(ReadPrefix + "Unknown error (0x80091234) - text", message);
    }

    [TestMethod]
    [DataRow(SocketError.ConnectionAborted)]
    [DataRow(SocketError.ConnectionReset)]
    public void AlertReadFailure_SchannelSocketTheServerResetAfterRefusing_IsTheAbortedReceiveNotAStatus(SocketError error)
    {
        var failure = new IOException("read failed", new SocketException((int)error));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false, serverRequestedClientCertificate: true, peerVerified: true);

        StringAssert.StartsWith(message, "Recv failure: Connection was ", StringComparison.Ordinal);
    }

    [TestMethod]
    public void AlertReadFailure_SchannelStatusInsideATlsTunnel_StaysTheAbortedReceive()
    {
        var failure = new IOException("read failed", new Win32Exception(unchecked((int)0x80090327)));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false, insideTlsTunnel: true);

        Assert.AreEqual("Recv failure: Connection was aborted", message);
    }
}
