using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// BL-6971: a server's <c>certificate_expired</c> alert (45) answering the ClientHello ends with exit 60,
/// <c>SSL certificate verification failed</c>, in the OpenSSL build (measured with curl 8.24.0, <c>curlimages/curl:8.24.0</c>);
/// <c>certificate_required</c> (116) ends with exit 98, <c>TLS cert problem: ...</c> (STD-526, BL-6997); every other
/// certificate alert (42, 43, 44, 46, 48) stays exit 35 with OpenSSL's error string.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private static byte[] FatalAlertRecord(byte alert) => [0x15, 3, 3, 0, 2, 2, alert];

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerSendsCertificateExpiredAlert_IsExitSixtyVerificationFailed()
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, FatalAlertRecord(45), DefaultRangeInsecure, events);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual("SSL certificate verification failed", result.ErrorMessage);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerSendsCertificateRequiredAlert_IsExitNinetyEightTlsCertProblem()
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, FatalAlertRecord(116), DefaultRangeInsecure, events);

        Assert.AreEqual(CurlExitCode.SslClientCert, result.ExitCode);
        Assert.AreEqual("TLS cert problem: error:0A00045C:SSL routines::tlsv13 alert certificate required", result.ErrorMessage);
        Assert.Contains(result.ErrorMessage!, events.Info);
    }

    [TestMethod]
    [DataRow((byte)42, "TLS connect error: error:0A000412:SSL routines::ssl/tls alert bad certificate")]
    [DataRow((byte)43, "TLS connect error: error:0A000413:SSL routines::ssl/tls alert unsupported certificate")]
    [DataRow((byte)44, "TLS connect error: error:0A000414:SSL routines::ssl/tls alert certificate revoked")]
    [DataRow((byte)46, "TLS connect error: error:0A000416:SSL routines::ssl/tls alert certificate unknown")]
    [DataRow((byte)48, "TLS connect error: error:0A000418:SSL routines::tlsv1 alert unknown ca")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerSendsAnotherCertificateAlert_IsExitThirtyFiveWithOpenSslsText(byte alert, string expected)
    {
        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, FatalAlertRecord(alert), DefaultRangeInsecure);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelBuildServerSendsCertificateExpiredAlert_IsStillExitThirtyFive()
    {
        var (result, _) = await HandshakeWithServerAnsweringAsync(SchannelBuild, FatalAlertRecord(45), DefaultRangeInsecure);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
    }
}
