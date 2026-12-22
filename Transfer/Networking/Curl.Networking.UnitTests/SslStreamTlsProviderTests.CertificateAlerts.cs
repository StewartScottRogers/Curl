using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-526, BL-6997: the server's <c>certificate_expired</c> (45) and <c>certificate_required</c> (116) alerts end a
/// handshake <see cref="System.Net.Security.SslStream" /> ran with the same exit codes as the hand-built client gives
/// them in the OpenSSL build, 60 and 98 (measured with curl 8.24.0, <c>curlimages/curl:8.24.0</c>). The handshake step is
/// replaced by one that throws as .NET on Linux does, so every platform runs both builds.
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    private const string CertificateRequiredLine = "TLS cert problem: error:0A00045C:SSL routines::tlsv13 alert certificate required";

    private static AuthenticationException ReceivedAlert(string openSslError) =>
        new("Authentication failed, see inner exception.", new InvalidOperationException(openSslError));

    // OpenSSL 3.0 words the older alerts "sslv3 alert"; the reason code is what names the alert.
    [TestMethod]
    [DataRow("error:0A000415:SSL routines::ssl/tls alert certificate expired", CurlExitCode.PeerFailedVerification, "SSL certificate verification failed")]
    [DataRow("error:0A000415:SSL routines::sslv3 alert certificate expired", CurlExitCode.PeerFailedVerification, "SSL certificate verification failed")]
    [DataRow("error:0A00045C:SSL routines::tlsv13 alert certificate required", CurlExitCode.SslClientCert, CertificateRequiredLine)]
    [DataRow("error:0A000414:SSL routines::ssl/tls alert certificate revoked", CurlExitCode.SslConnectError, "TLS connect error: error:0A000414:SSL routines::ssl/tls alert certificate revoked")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildHandshakeThrowsForAReceivedCertificateAlert_HasCurlsExitCodeAndEchoesItsLine(
        string openSslError, CurlExitCode exitCode, string message)
    {
        var events = new RecordingTransferEvents();

        var result = await ThrowingHandshakeAsync(new TlsClientOptions(Insecure: true), OpenSslBuild, ReceivedAlert(openSslError), events);

        Diagnostics.Assert("exit code", exitCode, result.ExitCode);
        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.IsTrue(result.IsErrorMessageEchoed);
        Assert.Contains(message, events.Info);
    }

    [TestMethod]
    [DataRow("error:0A000415:SSL routines::ssl/tls alert certificate expired")]
    [DataRow("error:0A00045C:SSL routines::tlsv13 alert certificate required")]
    public async Task AuthenticateAsClientAsync_SchannelBuildHandshakeThrowsWithAnOpenSslAlertString_IsStillExitThirtyFive(string openSslError)
    {
        var result = await ThrowingHandshakeAsync(
            new TlsClientOptions(Insecure: true), SchannelBuild, ReceivedAlert(openSslError), new RecordingTransferEvents());

        Diagnostics.Assert("exit code", CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
    }
}
