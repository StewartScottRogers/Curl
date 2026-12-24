using System.Net;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-407 (BL-6637, same family as STD-370): more malformed server records and alerts that the Schannel build reports with a different
/// status than the hand-built client or the SslStream route gave. Each row is what <c>C:\Windows\System32\curl.exe</c> 8.23.0 printed
/// against a server that read the ClientHello, sent the hex and closed (fitness review of 2026-12-10); the lines are the Schannel
/// dialect's, so the hand-built rows run on every platform.
/// </summary>
[TestClass]
public sealed class FitnessStd407Tests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const string NotReceived = "schannel: failed to receive handshake, SSL/TLS connection failed";

    private const string IllegalMessage = "schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";

    private const string InvalidToken =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";

    private const string InvalidParameter =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_PARAMETER (0x8009035d) - One or more of the parameters passed to the function was invalid.";

    private const string ContextExpired =
        "schannel: next InitializeSecurityContext failed: SEC_I_CONTEXT_EXPIRED (0x00090317) - The context has expired and can no longer be used.";

    private const string NoApplicationProtocol =
        "schannel: next InitializeSecurityContext failed: Unknown error (0x80090367) - No common application protocol exists between the client and the server. Application protocol negotiation failed.";

    private static AuthenticationException MalformedFrame() =>
        new("Authentication failed, see inner exception.", new IOException("Cannot determine the frame size or a corrupted frame was received."));

    // The hand-built client's routes: --cacert (system default range), --tlsv1.0 and --tlsv1.3.
    [TestMethod]
    [DataRow("15090900020228", TlsVersion.SystemDefault, TlsVersion.SystemDefault, IllegalMessage)]
    [DataRow("15090900020228", TlsVersion.Tls10, TlsVersion.SystemDefault, IllegalMessage)]
    [DataRow("15090900020228", TlsVersion.Tls13, TlsVersion.SystemDefault, IllegalMessage)]
    [DataRow("16090900040200000000", TlsVersion.SystemDefault, TlsVersion.SystemDefault, InvalidParameter)]
    [DataRow("16090900040200000000", TlsVersion.Tls10, TlsVersion.SystemDefault, InvalidParameter)]
    [DataRow("1603030000", TlsVersion.SystemDefault, TlsVersion.SystemDefault, NotReceived)]
    [DataRow("1603030000", TlsVersion.Tls10, TlsVersion.SystemDefault, NotReceived)]
    [DataRow("1603030000", TlsVersion.Tls13, TlsVersion.SystemDefault, NotReceived)]
    [DataRow("15030300020928", TlsVersion.SystemDefault, TlsVersion.SystemDefault, InvalidToken)]
    [DataRow("15030300020928", TlsVersion.Tls13, TlsVersion.SystemDefault, InvalidToken)]
    [DataRow("1503030003020a00", TlsVersion.SystemDefault, TlsVersion.SystemDefault, InvalidToken)]
    [DataRow("1503030003020a00", TlsVersion.Tls10, TlsVersion.SystemDefault, IllegalMessage)]
    [DataRow("150303000102", TlsVersion.Tls10, TlsVersion.SystemDefault, IllegalMessage)]
    [DataRow("16020000040e000000", TlsVersion.Tls10, TlsVersion.SystemDefault, IllegalMessage)]
    [DataRow("8003010001", TlsVersion.Tls10, TlsVersion.SystemDefault, InvalidToken)]
    [DataRow("15030300020278", TlsVersion.SystemDefault, TlsVersion.SystemDefault, NoApplicationProtocol)]
    [DataRow("15030300020278", TlsVersion.Tls10, TlsVersion.SystemDefault, NoApplicationProtocol)]
    [DataRow("15030300020100", TlsVersion.Tls10, TlsVersion.SystemDefault, IllegalMessage)]
    public async Task HandBuiltAuthenticateAsClientAsync_WithAServerThatSendsOneRecordAndCloses_PrintsTheLineSchannelCurlPrints(
        string replyHex, TlsVersion minimumVersion, TlsVersion maximumVersion, string expectedLine)
    {
        var options = new TlsClientOptions(Insecure: false, MinimumVersion: minimumVersion, MaximumVersion: maximumVersion);
        Diagnostics.Arrange("server reply", replyHex);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await server.ReadAtLeastAsync(new byte[5], 5, throwOnEndOfStream: false);
            await server.WriteAsync(Convert.FromHexString(replyHex));
            await server.FlushAsync();
            await server.DisposeAsync();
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
    [DataRow(TlsAlertDescription.NoApplicationProtocol, false, NoApplicationProtocol)]
    [DataRow(TlsAlertDescription.UnknownCa, false, IllegalMessage)]
    [DataRow(TlsAlertDescription.CloseNotify, true, IllegalMessage)]
    [DataRow(TlsAlertDescription.UserCanceled, true, NotReceived)]
    public void SchannelHandBuiltHandshakeFailure_ForAnAlertTheServerSentUnderATls10Minimum_IsTheStatusSchannelReturns(TlsAlertDescription alert, bool isWarning, string expectedLine)
    {
        var failure = new TlsHandshakeFailure(alert, null) { Origin = TlsHandshakeFailureOrigin.AlertReceived, ServerAlertWasWarning = isWarning };

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, TlsVersion.Tls10, TlsVersion.SystemDefault);

        Diagnostics.Assert("message", expectedLine, message);
        Assert.AreEqual(expectedLine, message);
    }

    [TestMethod]
    public void SchannelHandBuiltHandshakeFailure_ForCloseNotifyWithoutATls10Minimum_IsContextExpired()
    {
        var failure = new TlsHandshakeFailure(TlsAlertDescription.CloseNotify, null) { Origin = TlsHandshakeFailureOrigin.AlertReceived, ServerAlertWasWarning = true };

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, TlsVersion.SystemDefault, TlsVersion.SystemDefault);

        Diagnostics.Assert("message", ContextExpired, message);
        Assert.AreEqual(ContextExpired, message);
    }

    [TestMethod]
    [DataRow(Curl.Tls.TlsContentType.Handshake, TlsVersion.SystemDefault, TlsVersion.Tls12, IllegalMessage)]
    [DataRow(Curl.Tls.TlsContentType.Handshake, TlsVersion.SystemDefault, TlsVersion.Tls13, InvalidParameter)]
    [DataRow(Curl.Tls.TlsContentType.Alert, TlsVersion.SystemDefault, TlsVersion.SystemDefault, IllegalMessage)]
    public void SchannelHandBuiltHandshakeFailure_ForARecordVersionAboveTls_IsToldApartByContentTypeAndCeiling(Curl.Tls.TlsContentType contentType, TlsVersion minimumVersion, TlsVersion maximumVersion, string expectedLine)
    {
        var failure = new TlsHandshakeFailure(TlsAlertDescription.ProtocolVersion, null) { ReceivedMalformedRecord = true, ReceivedRecordVersionAboveTls = true, MalformedRecordContentType = contentType };

        var message = TlsFailureMessages.SchannelHandBuiltHandshakeFailure(failure, minimumVersion, maximumVersion);

        Diagnostics.Assert("message", expectedLine, message);
        Assert.AreEqual(expectedLine, message);
    }

    // The SslStream route: -k, --ssl-no-revoke and -k --tlsv1.2 --tls-max 1.2.
    [TestMethod]
    [DataRow(true, TlsVersion.SystemDefault, IllegalMessage)]
    [DataRow(true, TlsVersion.Tls12, IllegalMessage)]
    [DataRow(false, TlsVersion.Tls12, IllegalMessage)]
    [DataRow(false, TlsVersion.SystemDefault, InvalidParameter)]
    public void SchannelSslConnectError_ForAFirstRecordVersionAboveTls_IsToldApartByContentTypeAndCeiling(bool isAlertRecord, TlsVersion maximumVersion, string expectedLine)
    {
        var message = TlsFailureMessages.SchannelSslConnectError(new ServerRecordVersionAboveTlsException(MalformedFrame(), isAlertRecord), maximumVersion);

        Diagnostics.Assert("message", expectedLine, message);
        Assert.AreEqual(expectedLine, message);
    }

    [TestMethod]
    public void SchannelSslConnectError_ForAFirstRecordWithAnSslv2Header_IsInvalidToken()
    {
        var message = TlsFailureMessages.SchannelSslConnectError(new ServerSslv2RecordException(new IOException("Received an unexpected EOF or 0 bytes from the transport stream.")), TlsVersion.SystemDefault);

        Diagnostics.Assert("message", InvalidToken, message);
        Assert.AreEqual(InvalidToken, message);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("15090900020228", TlsVersion.SystemDefault, IllegalMessage)]
    [DataRow("16090900040200000000", TlsVersion.SystemDefault, InvalidParameter)]
    [DataRow("16090900040200000000", TlsVersion.Tls12, IllegalMessage)]
    [DataRow("8003010001", TlsVersion.SystemDefault, InvalidToken)]
    [DataRow("8003010001", TlsVersion.Tls12, InvalidToken)]
    public async Task SslStreamAuthenticateAsClientAsync_WithAServerThatSendsOneRecordAndCloses_PrintsTheLineSchannelCurlPrints(string replyHex, TlsVersion maximumVersion, string expectedLine)
    {
        Diagnostics.Arrange("server reply", replyHex);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await server.ReadAtLeastAsync(new byte[5], 5, throwOnEndOfStream: false);
            await server.WriteAsync(Convert.FromHexString(replyHex));
            await server.FlushAsync();
            await server.DisposeAsync();
        });

        var options = new TlsClientOptions(Insecure: true, MinimumVersion: maximumVersion == TlsVersion.Tls12 ? TlsVersion.Tls12 : TlsVersion.SystemDefault, MaximumVersion: maximumVersion);
        var result = await new SslStreamTlsProvider(options, matchesSchannelBuild: true).AuthenticateAsClientAsync(
            new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), "localhost", CancellationToken.None);
        await client.DisposeAsync();
        await serverTask;

        Diagnostics.Assert("error message", expectedLine, result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(expectedLine, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("15090900", true, true, false)]
    [DataRow("16090900", false, true, false)]
    [DataRow("8003010001", false, false, true)]
    [DataRow("1603030004", false, false, false)]
    [DataRow("", false, false, false)]
    public async Task FirstRecord_AfterReadingTheHeader_NamesAnAlertRecordAndAnSslv2Header(string receivedHex, bool isAlert, bool aboveTls, bool isSslv2)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        var received = Convert.FromHexString(receivedHex);
        Diagnostics.Arrange("received", receivedHex);
        if (received.Length > 0)
        {
            await server.WriteAsync(received);
            await stream.ReadExactlyAsync(new byte[received.Length]);
        }

        Diagnostics.Assert("alert", isAlert, stream.FirstRecordIsAlert);
        Assert.AreEqual(isAlert, stream.FirstRecordIsAlert);
        Assert.AreEqual(aboveTls, stream.FirstRecordVersionAboveTls && !isSslv2);
        Assert.AreEqual(isSslv2, stream.FirstRecordIsSslv2Header);
    }

    [TestMethod]
    public async Task NameRecordVersion_ForAnAlertRecordWithAVersionAboveThree_MarksItAsAnAlert()
    {
        var named = SslStreamTlsProvider.NameRecordVersion(MalformedFrame(), await TransportThatReceivedAsync(0x15, 0x09));

        Assert.IsTrue(((ServerRecordVersionAboveTlsException)named).IsAlertRecord);
    }

    [TestMethod]
    public async Task NameRecordVersion_ForAnSslv2HeaderFollowedByTheEndOfTheStream_NamesTheHeader()
    {
        var failure = new IOException("Received an unexpected EOF or 0 bytes from the transport stream.");

        var named = SslStreamTlsProvider.NameRecordVersion(failure, await TransportThatReceivedAsync(0x80, 0x03));

        Assert.IsInstanceOfType<ServerSslv2RecordException>(named);
        Assert.AreSame(failure, named.InnerException);
    }

    private static async Task<ConnectionStream> TransportThatReceivedAsync(params byte[] bytes)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var stream = new ConnectionStream(new StreamConnection(client, null));
        await server.WriteAsync(bytes);
        await stream.ReadExactlyAsync(new byte[bytes.Length]);
        return stream;
    }
}
