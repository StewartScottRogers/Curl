using System.Net;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-331 (BL-6485): with <c>--cacert</c> or <c>--proxy-cacert</c> on the Schannel build the hand-built TLS
/// client reported every handshake failure as <c>SEC_E_ILLEGAL_MESSAGE</c> and an <c>unknown_ca</c> alert as exit 35.
/// Each row is what <c>C:\Windows\System32\curl.exe</c> 8.23.0 printed against a server that read the ClientHello,
/// sent one record and closed; the lines are the Schannel dialect's, so these tests run on every platform.
/// </summary>
[TestClass]
public sealed class FitnessStd331Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const string FatalAlertReceived =
        "schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";

    private const string Prefix = "schannel: next InitializeSecurityContext failed: ";

    [TestMethod]
    [DataRow(20, Prefix + "SEC_E_MESSAGE_ALTERED (0x8009030f) - The message or signature supplied for verification has been altered")]
    [DataRow(21, Prefix + "SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.")]
    [DataRow(30, Prefix + "SEC_E_MESSAGE_ALTERED (0x8009030f) - The message or signature supplied for verification has been altered")]
    [DataRow(42, Prefix + "SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.")]
    [DataRow(43, Prefix + "SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.")]
    [DataRow(44, Prefix + "CRYPT_E_REVOKED (0x80092010) - The certificate is revoked.")]
    [DataRow(45, Prefix + "SEC_E_CERT_EXPIRED (0x80090328) - The received certificate has expired.")]
    [DataRow(46, Prefix + "SEC_E_CERT_UNKNOWN (0x80090327) - An unknown error occurred while processing the certificate.")]
    [DataRow(48, "schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.")]
    [DataRow(49, Prefix + "SEC_E_LOGON_DENIED (0x8009030c) - The logon attempt failed")]
    [DataRow(51, Prefix + "SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.")]
    [DataRow(70, Prefix + "SEC_E_UNSUPPORTED_FUNCTION (0x80090302) - The function requested is not supported")]
    [DataRow(71, Prefix + "SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.")]
    [DataRow(80, Prefix + "SEC_E_INTERNAL_ERROR (0x80090304) - The Local Security Authority cannot be contacted")]
    [DataRow(120, Prefix + "Unknown error (0x80090367) - No common application protocol exists between the client and the server. Application protocol negotiation failed.")]
    [DataRow(0, FatalAlertReceived)]
    [DataRow(10, FatalAlertReceived)]
    [DataRow(22, FatalAlertReceived)]
    [DataRow(40, FatalAlertReceived)]
    [DataRow(47, FatalAlertReceived)]
    [DataRow(50, FatalAlertReceived)]
    [DataRow(116, FatalAlertReceived)]
    [DataRow(255, FatalAlertReceived)]
    public void SchannelHandBuiltHandshakeFailure_NamesTheStatusSchannelReturnsForAFatalAlert(int alert, string expected)
    {
        var failure = new TlsHandshakeFailure((TlsAlertDescription)alert, null) { Origin = TlsHandshakeFailureOrigin.AlertReceived };

        Diagnostics.Arrange("fatal alert", alert);

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, TlsVersion.SystemDefault, TlsVersion.SystemDefault);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", expected, message);

        Assert.AreEqual(expected, message);
    }

    [TestMethod]
    [DataRow(0, Prefix + "SEC_I_CONTEXT_EXPIRED (0x00090317) - The context has expired and can no longer be used.")]
    [DataRow(10, "schannel: failed to receive handshake, SSL/TLS connection failed")]
    [DataRow(40, "schannel: failed to receive handshake, SSL/TLS connection failed")]
    [DataRow(48, "schannel: failed to receive handshake, SSL/TLS connection failed")]
    [DataRow(112, "schannel: failed to receive handshake, SSL/TLS connection failed")]
    [DataRow(120, "schannel: failed to receive handshake, SSL/TLS connection failed")]
    public void SchannelHandBuiltHandshakeFailure_NamesAWarningAlertApartFromAFatalOne(int alert, string expected)
    {
        var failure = new TlsHandshakeFailure((TlsAlertDescription)alert, null) { Origin = TlsHandshakeFailureOrigin.AlertReceived, ServerAlertWasWarning = true };

        Diagnostics.Arrange("warning alert", alert);

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, TlsVersion.SystemDefault, TlsVersion.SystemDefault);

        Diagnostics.Act("message", message);
        Diagnostics.Assert("message", expected, message);

        Assert.AreEqual(expected, message);
    }

    [TestMethod]
    [DataRow(TlsAlertDescription.UnexpectedMessage)]
    [DataRow(TlsAlertDescription.ProtocolVersion)]
    public void SchannelHandBuiltHandshakeFailure_IsInvalidTokenForARecordThatIsNoTlsRecord(TlsAlertDescription alertSent)
    {
        var failure = new TlsHandshakeFailure(alertSent, null) { ReceivedMalformedRecord = true };

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, TlsVersion.SystemDefault, TlsVersion.SystemDefault);

        Diagnostics.Assert("message", TlsFailureMessages.SchannelInvalidToken, message);
        Assert.AreEqual("schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid", message);
    }

    [TestMethod]
    [DataRow(48, false, CurlExitCode.PeerFailedVerification)]
    [DataRow(48, true, CurlExitCode.SslConnectError)]
    [DataRow(80, false, CurlExitCode.SslConnectError)]
    [DataRow(40, false, CurlExitCode.SslConnectError)]
    public void SchannelHandBuiltHandshakeExitCode_IsSixtyOnlyForAFatalUnknownCaAlert(int alert, bool warning, CurlExitCode expected)
    {
        var failure = new TlsHandshakeFailure((TlsAlertDescription)alert, null) { Origin = TlsHandshakeFailureOrigin.AlertReceived, ServerAlertWasWarning = warning };

        var exitCode = TlsFailureMessages.SchannelHandBuiltHandshakeExitCode(failure, TlsVersion.SystemDefault, TlsVersion.SystemDefault);

        Diagnostics.Assert("exit code", expected, exitCode);
        Assert.AreEqual(expected, exitCode);
    }

    [TestMethod]
    public void SchannelHandBuiltHandshakeExitCode_IsThirtyFiveForARecordThatIsNoTlsRecord()
    {
        var failure = new TlsHandshakeFailure(TlsAlertDescription.UnexpectedMessage, null) { ReceivedMalformedRecord = true };

        var exitCode = TlsFailureMessages.SchannelHandBuiltHandshakeExitCode(failure, TlsVersion.SystemDefault, TlsVersion.SystemDefault);

        Diagnostics.Assert("exit code", CurlExitCode.SslConnectError, exitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, exitCode);
    }

    [TestMethod]
    [DataRow(true, "1503030002 0230", CurlExitCode.PeerFailedVerification, "schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.")]
    [DataRow(true, "1503030002 0250", CurlExitCode.SslConnectError, Prefix + "SEC_E_INTERNAL_ERROR (0x80090304) - The Local Security Authority cannot be contacted")]
    [DataRow(true, "1503030002 0128", CurlExitCode.SslConnectError, "schannel: failed to receive handshake, SSL/TLS connection failed")]
    [DataRow(true, "48545450 2F312E3120343030", CurlExitCode.SslConnectError, Prefix + "SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid")]
    [DataRow(false, "1503030002 0230", CurlExitCode.SslConnectError, "TLS connect error: error:0A000418:SSL routines::tlsv1 alert unknown ca")]
    public async Task HandBuiltAuthenticateAsClientAsync_WithAServerThatSendsOneRecordAndCloses_FailsAsTheBuildBeingMatchedDoes(
        bool matchesSchannelBuild,
        string replyHex,
        CurlExitCode expectedExitCode,
        string expectedLine)
    {
        var options = new TlsClientOptions(Insecure: false);
        Diagnostics.Arrange("build", matchesSchannelBuild ? "Schannel" : "OpenSSL");
        Diagnostics.Arrange("server reply", replyHex);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await server.ReadAtLeastAsync(new byte[5], 5, throwOnEndOfStream: false);
            await server.WriteAsync(Convert.FromHexString(replyHex.Replace(" ", string.Empty, StringComparison.Ordinal)));
            await server.FlushAsync();
        });

        var result = await new HandBuiltTlsProvider(options, matchesSchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance).AuthenticateAsClientAsync(
            new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);
        await client.DisposeAsync();
        await serverTask;

        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Assert("error message", expectedLine, result.ErrorMessage);
        Assert.AreEqual(expectedExitCode, result.ExitCode);
        Assert.AreEqual(expectedLine, result.ErrorMessage);
    }
}
