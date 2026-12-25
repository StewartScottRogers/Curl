using System.ComponentModel;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-497, STD-502 and STD-444 (BL-6910): the text of a TLS failure that a malformed record, a missing close_notify or a
/// certificate_revoked alert causes. The OpenSSL rows are what <c>curlimages/curl:8.24.0</c> printed against a TLS 1.3 server that sent
/// the bytes (a record of 32 bytes that decrypts under no key, a record declaring 0x4801 bytes, a handshake record declaring 0x4801 bytes,
/// the SSLv2-format header <c>80 03 00 00 00</c>, a warning close_notify, a TCP close after the request); the exceptions are those
/// <see cref="System.Net.Security.SslStream" /> threw on .NET 10 on Linux for the same bytes. The Schannel rows are what
/// <c>C:\Windows\System32\curl.exe</c> 8.23.0 printed. Each build's text is pinned through the build flag, so every row runs on every platform.
/// </summary>
[TestClass]
public sealed class FitnessStd497Tests
{
    private const string OpenSslReadPrefix = "OpenSSL SSL_read: OpenSSL/3.5.5: ";

    private const string CertificateRevoked =
        "schannel: next InitializeSecurityContext failed: CRYPT_E_REVOKED (0x80092010) - The certificate is revoked.";

    private const string UnexpectedEof = "Received an unexpected EOF or 0 bytes from the transport stream.";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    // How .NET 10 on Linux words the read of a record OpenSSL refused: the error string is the innermost exception's message.
    private static IOException LinuxReadFailure(string openSslError) =>
        new("The decryption operation failed, see inner exception.", new InvalidOperationException("Decrypt failed with OpenSSL error - SSL_ERROR_SSL.", new InvalidOperationException(openSslError)));

    [TestMethod]
    [DataRow("error:0A000119:SSL routines::decryption failed or bad record mac", "error:0A000119:SSL routines::decryption failed or bad record mac", DisplayName = "a record that decrypts under no key")]
    [DataRow("error:0A0000C6:SSL routines::packet length too long", "error:0A000096:SSL routines::encrypted length too long", DisplayName = "an encrypted record declaring 0x4801 bytes")]
    [DataRow("error:0A00045C:SSL routines::tlsv13 alert certificate required", "error:0A00045C:SSL routines::tlsv13 alert certificate required", DisplayName = "a real alert OpenSSL names")]
    public void AlertReadFailure_InTheOpenSslBuildWhenOpenSslNamedTheRecordError_IsThatErrorAsCurlPrintsIt(string openSslError, string expectedError)
    {
        Diagnostics.Arrange("OpenSSL error in the exception chain", openSslError);

        var message = TlsFailureMessages.AlertReadFailure(LinuxReadFailure(openSslError), matchesSchannelBuild: false, presentedClientCertificate: false);

        Diagnostics.Assert("message", OpenSslReadPrefix + expectedError + ", errno 0", message);
        Assert.AreEqual(OpenSslReadPrefix + expectedError + ", errno 0", message);
    }

    [TestMethod]
    [DataRow(false, "Unexpected TLS EOF (missing close_notify)", DisplayName = "OpenSSL build, curl 8.24.0")]
    [DataRow(true, "schannel: server closed abruptly (missing close_notify)", DisplayName = "Schannel build")]
    public void MissingCloseNotify_IsEachBuildsText(bool matchesSchannelBuild, string expected) =>
        Assert.AreEqual(expected, TlsFailureMessages.MissingCloseNotify(matchesSchannelBuild));

    [TestMethod]
    public void OpenSslSslConnectError_ForTheServersCloseNotifyDuringTheHandshake_IsAnEmptyErrorQueue()
    {
        var failure = new AuthenticationException("Authentication failed, see inner exception.", new InvalidOperationException("SSL Handshake failed with OpenSSL error - SSL_ERROR_ZERO_RETURN."));

        Assert.AreEqual("TLS connect error: error:00000000:lib(0)::reason(0)", TlsFailureMessages.OpenSslSslConnectError(failure));
    }

    [TestMethod]
    public void OpenSslSslConnectError_ForAnOversizedHandshakeRecordOpenSslNamed_IsDataLengthTooLong()
    {
        var failure = new AuthenticationException("Authentication failed, see inner exception.", new InvalidOperationException("error:0A0000C6:SSL routines::packet length too long"));

        Assert.AreEqual("TLS connect error: error:0A000092:SSL routines::data length too long", TlsFailureMessages.OpenSslSslConnectError(failure));
    }

    [TestMethod]
    public void OpenSslSslConnectError_ForAnOversizedFirstRecordSslStreamReportedAsTheEndOfTheStream_IsDataLengthTooLong()
    {
        var failure = new ServerRecordTooLongException(new IOException(UnexpectedEof));

        Assert.AreEqual("TLS connect error: error:0A000092:SSL routines::data length too long", TlsFailureMessages.OpenSslSslConnectError(failure));
    }

    [TestMethod]
    public void OpenSslSslConnectError_ForAnSslv2FormatFirstRecord_IsUnexpectedMessage()
    {
        var failure = new ServerSslv2RecordException(new IOException(UnexpectedEof));

        Assert.AreEqual("TLS connect error: error:0A0000F4:SSL routines::unexpected message", TlsFailureMessages.OpenSslSslConnectError(failure));
    }

    [TestMethod]
    public void OpenSslSslConnectError_ForTheEndOfTheStreamAloneDuringTheHandshake_IsStillUnexpectedEof()
    {
        var failure = new IOException(UnexpectedEof);

        Assert.AreEqual("TLS connect error: error:0A000126:SSL routines::unexpected eof while reading", TlsFailureMessages.OpenSslSslConnectError(failure));
    }

    [TestMethod]
    [DataRow(0x16, 0x4801, true, DisplayName = "handshake record declaring 0x4801")]
    [DataRow(0x17, 0x4801, true, DisplayName = "application data record declaring 0x4801")]
    [DataRow(0x16, 0x4000, false, DisplayName = "handshake record declaring exactly 16384")]
    [DataRow(0x80, 0x4801, false, DisplayName = "SSLv2-format header")]
    [DataRow(0x41, 0x4801, false, DisplayName = "no TLS content type")]
    public async Task FirstRecordExceedsPlaintextLimit_AfterReadingTheHeader_NamesATlsRecordDeclaringMoreThan16384(int contentType, int length, bool expected)
    {
        var stream = await TransportThatReceivedAsync((byte)contentType, 0x03, 0x03, (byte)(length >> 8), (byte)length);

        Diagnostics.Assert("exceeds", expected, stream.FirstRecordExceedsPlaintextLimit);
        Assert.AreEqual(expected, stream.FirstRecordExceedsPlaintextLimit);
    }

    [TestMethod]
    public async Task FirstRecordExceedsPlaintextLimit_BeforeTheWholeHeaderArrived_IsFalse()
    {
        var stream = await TransportThatReceivedAsync(0x16, 0x03, 0x03, 0x48);

        Assert.IsFalse(stream.FirstRecordExceedsPlaintextLimit);
    }

    [TestMethod]
    public async Task NameRecordVersion_ForAnOversizedFirstRecord_NamesIt()
    {
        var failure = new IOException(UnexpectedEof);

        var named = SslStreamTlsProvider.NameRecordVersion(failure, await TransportThatReceivedAsync(0x16, 0x03, 0x03, 0x48, 0x01));

        Assert.IsInstanceOfType<ServerRecordTooLongException>(named);
        Assert.AreSame(failure, named.InnerException);
    }

    [TestMethod]
    public async Task NameRecordVersion_ForARecordOfAnyOtherLength_KeepsTheFailure()
    {
        var failure = new IOException(UnexpectedEof);

        Assert.AreSame(failure, SslStreamTlsProvider.NameRecordVersion(failure, await TransportThatReceivedAsync(0x16, 0x03, 0x03, 0x00, 0x20)));
    }

    // The Schannel build, for an application data record of 32 bytes and of 0x4801 bytes: SslStream's Win32Exception carries SEC_E_DECRYPT_FAILURE.
    [TestMethod]
    public void AlertReadFailure_InTheSchannelBuildForARecordThatCannotBeDecrypted_NamesDecryptFailureWithTheSystemsText()
    {
        var failure = new IOException("The decryption operation failed, see inner exception.", new Win32Exception(unchecked((int)0x80090330), "The specified data could not be decrypted."));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false);

        Assert.AreEqual("schannel: failed to read data from server: SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.", message);
    }

    // STD-444: the Schannel build, for the certificate_revoked alert a server sent after the ClientHello.
    [TestMethod]
    public void SchannelSslConnectError_ForTheInternalExceptionHoldingCryptERevoked_NamesTheStatus()
    {
        var failure = new InvalidOperationException("Exception of type 'System.Net.InternalException' was thrown. -2146885616");

        Diagnostics.Assert("message", CertificateRevoked, TlsFailureMessages.SchannelSslConnectError(failure, TlsVersion.SystemDefault));
        Assert.AreEqual(CertificateRevoked, TlsFailureMessages.SchannelSslConnectError(failure, TlsVersion.SystemDefault));
        Assert.AreEqual(CertificateRevoked, TlsFailureMessages.SchannelSslConnectError(failure, TlsVersion.Tls12));
    }

    [TestMethod]
    public void SchannelSslConnectError_ForCryptERevokedAsAWin32Exception_NamesTheStatus()
    {
        var failure = new AuthenticationException("Authentication failed, see inner exception.", new Win32Exception(unchecked((int)0x80092010), "The certificate is revoked."));

        Assert.AreEqual(CertificateRevoked, TlsFailureMessages.SchannelSslConnectError(failure, TlsVersion.SystemDefault));
    }

    [TestMethod]
    public void SchannelSslConnectError_ForAnInternalExceptionHoldingAnyOtherStatus_IsStillHandshakeNotReceived()
    {
        var failure = new InvalidOperationException("Exception of type 'System.Net.InternalException' was thrown. -2146885617");

        Assert.AreEqual("schannel: failed to receive handshake, SSL/TLS connection failed", TlsFailureMessages.SchannelSslConnectError(failure, TlsVersion.SystemDefault));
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
