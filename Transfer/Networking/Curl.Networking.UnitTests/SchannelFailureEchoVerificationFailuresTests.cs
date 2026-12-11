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

    [TestMethod]
    public void Report_ACertificateVerificationFailureInTheOpenSslBuild_IsNotEchoed()
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "SSL certificate problem: self-signed certificate");

        TlsFailureEcho.Report(events, matchesSchannelBuild: false, failure);

        Assert.AreEqual(0, events.Info.Count);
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

    [TestMethod]
    [DataRow(CurlExitCode.SslPinnedPubKeyNotMatch)]
    [DataRow(CurlExitCode.SslInvalidCertStatus)]
    public void Report_AFailureThatIsNeitherExit35NorExit60_IsNotEchoed(CurlExitCode exitCode)
    {
        var events = new RecordingTransferEvents();
        var failure = ConnectResult.Failed(exitCode, "schannel: some other failure");

        TlsFailureEcho.Report(events, matchesSchannelBuild: true, failure);

        Assert.AreEqual(0, events.Info.Count);
    }
}
