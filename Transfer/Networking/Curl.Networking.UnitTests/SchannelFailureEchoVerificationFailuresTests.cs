using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins that the Schannel build echoes the <c>--cacert</c> verification failures of exit 60 under
/// <c>-v</c> before <c>closing connection #0</c>, as curl 8.23.0's <c>failf</c> does (STD-285,
/// BL-6396), and that nothing else a handshake can end with is echoed by mistake.
/// </summary>
[TestClass]
public sealed class TlsFailureEchoVerificationFailuresTests
{
    [TestMethod]
    [DataRow("schannel: trust for this certificate or one of the certificates in the certificate chain has been revoked")]
    [DataRow("schannel: the revocation status is unknown")]
    [DataRow("schannel: error 0x00008000")]
    [DataRow("schannel: the certificate or certificate chain is based on an untrusted root")]
    [DataRow("schannel: the certificate chain is incomplete")]
    public void Report_ACertificateVerificationFailureOfExit60_IsEchoedAsAnInfoLine(string message)
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, message);

        var reported = TlsFailureEcho.Report(events, matchesSchannelBuild: true, failure);

        Assert.AreEqual(message, reported.ErrorMessage);
        Assert.IsTrue(reported.IsErrorMessageEchoed);
        CollectionAssert.AreEqual(new[] { message }, events.Info);
    }

    // STD-401 (BL-6710): curl 8.23.0's OpenSSL build writes its exit 60 and exit 91 failf text under -v, and
    // nothing for a pin refusal, which has a line of its own.
    [TestMethod]
    [DataRow(CurlExitCode.PeerFailedVerification, "SSL certificate OpenSSL verify result: unable to get local issuer certificate (20)", true)]
    [DataRow(CurlExitCode.SslInvalidCertStatus, "No OCSP response received", true)]
    [DataRow(CurlExitCode.SslPinnedPubKeyNotMatch, "SSL: public key does not match pinned public key", false)]
    public void Report_AVerificationFailureInTheOpenSslBuild_IsEchoedUnlessItIsAPinRefusal(CurlExitCode exitCode, string message, bool echoed)
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(exitCode, message);

        var reported = TlsFailureEcho.Report(events, matchesSchannelBuild: false, failure);

        Assert.AreEqual(echoed, reported.IsErrorMessageEchoed);
        CollectionAssert.AreEqual(echoed ? new[] { message } : Array.Empty<string>(), events.Info.ToArray());
    }

    // STD-372: curl's OpenSSL build writes its exit 35 failf text under -v as well.
    [TestMethod]
    public void Report_AConnectErrorOfExit35InTheOpenSslBuild_IsEchoedAsAnInfoLine()
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(CurlExitCode.SslConnectError, "TLS connect error: error:0A000410:SSL routines::ssl/tls alert handshake failure");

        var reported = TlsFailureEcho.Report(events, matchesSchannelBuild: false, failure);

        Assert.AreEqual(failure.ErrorMessage, reported.ErrorMessage);
        Assert.IsTrue(reported.IsErrorMessageEchoed);
        CollectionAssert.AreEqual(new[] { failure.ErrorMessage }, events.Info);
    }

    // The Schannel build checks --cert-status only where --http3 falls back to TCP, as curl's LibreSSL build, which writes the refusal (curl 8.24.0, ADR-1822).
    [TestMethod]
    public void Report_ARefusedStapledStatusInTheSchannelBuild_IsEchoedAsAnInfoLine()
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(CurlExitCode.SslInvalidCertStatus, "No OCSP response received");

        var reported = TlsFailureEcho.Report(events, matchesSchannelBuild: true, failure);

        Assert.IsTrue(reported.IsErrorMessageEchoed);
        CollectionAssert.AreEqual(new[] { "No OCSP response received" }, events.Info);
    }

    [TestMethod]
    public void Report_AFailureThatIsNoneOfExits35And60And91_IsNotEchoed()
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(CurlExitCode.SslPinnedPubKeyNotMatch, "schannel: some other failure");

        TlsFailureEcho.Report(events, matchesSchannelBuild: true, failure);

        Assert.AreEqual(0, events.Info.Count);
    }
}
