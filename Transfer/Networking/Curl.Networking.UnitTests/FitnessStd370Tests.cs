using System.Net;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-370 (BL-6557): on the Schannel build the hand-built TLS client named some malformed server records with the wrong status.
/// Each row is what <c>C:\Windows\System32\curl.exe</c> 8.23.0 printed against a server that read the ClientHello, sent
/// the hex and closed (measured 2026-12-09); the lines are the Schannel dialect's, so these tests run on every platform.
/// </summary>
[TestClass]
public sealed class FitnessStd370Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const string NotReceived = "schannel: failed to receive handshake, SSL/TLS connection failed";

    private const string InvalidToken =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";

    private const string InvalidParameter =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_PARAMETER (0x8009035d) - One or more of the parameters passed to the function was invalid.";

    [TestMethod]
    [DataRow("1703030005aabbccddee", NotReceived)]
    [DataRow("16030348000200", NotReceived)]
    [DataRow("1503030003020a00", InvalidToken)]
    [DataRow("150303000102", InvalidToken)]
    [DataRow("16090900040200000000", InvalidParameter)]
    [DataRow("16020000040200000000", InvalidToken)]
    public async Task HandBuiltAuthenticateAsClientAsync_WithAServerThatSendsOneRecordAndCloses_PrintsTheLineSchannelCurlPrints(string replyHex, string expectedLine)
    {
        var options = new TlsClientOptions(Insecure: false);
        Diagnostics.Arrange("server reply", replyHex);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await server.ReadAtLeastAsync(new byte[5], 5, throwOnEndOfStream: false);
            await server.WriteAsync(Convert.FromHexString(replyHex));
            await server.FlushAsync();
        });

        var result = await new HandBuiltTlsProvider(options, true, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance).AuthenticateAsClientAsync(
            new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);
        await client.DisposeAsync();
        await serverTask;

        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Assert("error message", expectedLine, result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(expectedLine, result.ErrorMessage);
    }

    [TestMethod]
    public void SchannelHandBuiltHandshakeFailure_ForARecordVersionAboveTls_IsInvalidParameter()
    {
        var failure = new TlsHandshakeFailure(TlsAlertDescription.ProtocolVersion, null) { ReceivedMalformedRecord = true, ReceivedRecordVersionAboveTls = true };

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, TlsVersion.SystemDefault, TlsVersion.SystemDefault);

        Diagnostics.Assert("message", InvalidParameter, message);
        Assert.AreEqual(InvalidParameter, message);
    }

    [TestMethod]
    public void SchannelHandBuiltHandshakeFailure_ForAnUnacceptableRecord_IsHandshakeNotReceived()
    {
        var failure = new TlsHandshakeFailure(TlsAlertDescription.RecordOverflow, null) { ReceivedUnacceptableRecord = true };

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, TlsVersion.SystemDefault, TlsVersion.SystemDefault);

        Diagnostics.Assert("message", NotReceived, message);
        Assert.AreEqual(NotReceived, message);
    }
}
