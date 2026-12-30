using System.ComponentModel;
using System.Net.Security;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A handshake message that Schannel refuses once connected, such as a malformed TLS 1.3 session ticket, ends the read as a failed
/// handshake does: exit 35 and the <c>InitializeSecurityContext</c> line (BL-7414, ADR-1991; measured with curl 8.24.0's Schannel
/// build). The failures are those <see cref="SslStream" /> throws on Windows, given here by a stream that only throws.
/// </summary>
[TestClass]
public sealed class MalformedMessageAfterHandshakeTests
{
    private const string InvalidToken =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid";

    private const string InvalidParameter =
        "schannel: next InitializeSecurityContext failed: SEC_E_INVALID_PARAMETER (0x8009035d) - One or more of the parameters passed to the function was invalid.";

    private static IOException ReadFailed(Exception inner) => new("The read operation failed, see inner exception.", inner);

    // What SslStream throws for a malformed NewSessionTicket or CertificateRequest.
    private static IOException RefusedToken() => ReadFailed(new AuthenticationException(
        "Authentication failed, see inner exception.",
        new Win32Exception(unchecked((int)0x80090308), "The token supplied to the function is invalid")));

    // What it throws for an empty CertificateRequest: System.Net.InternalException, which only .NET can make.
    private static InvalidOperationException EmptyRequest() => new("Exception of type 'System.Net.InternalException' was thrown. -2146892963");

    // A record that does not decrypt has no AuthenticationException around the status.
    private static IOException UndecryptableRecord() => ReadFailed(new Win32Exception(unchecked((int)0x80090330), "The specified data could not be decrypted."));

    [TestMethod]
    public async Task ReadAsync_MessageSchannelRefuses_IsExit35WithTheHandshakesLine()
    {
        await AssertReadFailsAsync(RefusedToken(), CurlExitCode.SslConnectError, InvalidToken);
        await AssertReadFailsAsync(ReadFailed(EmptyRequest()), CurlExitCode.SslConnectError, InvalidParameter);
    }

    [TestMethod]
    public async Task ReadAsync_RecordThatDoesNotDecrypt_IsStillExit56() =>
        await AssertReadFailsAsync(
            UndecryptableRecord(),
            CurlExitCode.RecvError,
            "schannel: failed to read data from server: SEC_E_DECRYPT_FAILURE (0x80090330) - The specified data could not be decrypted.");

    // Not measured inside a tunnel (ADR-1991): the status is named, as an alert's is there, with the exit code of a failed read.
    [TestMethod]
    public async Task ReadAsync_MessageSchannelRefusesInsideAnHttpsProxysTunnel_IsAFailedReadThatNamesTheStatus() =>
        await AssertReadFailsAsync(RefusedToken(), CurlExitCode.RecvError, "schannel: failed to read data from server: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid", insideTlsTunnel: true);

    [TestMethod]
    public void SchannelHandshakeMessageReadFailure_AuthenticationFailureWithoutAStatus_IsNoHandshakeMessage() =>
        Assert.IsNull(TlsFailureMessages.SchannelHandshakeMessageReadFailure(ReadFailed(new AuthenticationException("Authentication failed."))));

    [TestMethod]
    public void SchannelSslConnectError_EmptyCertificateRequestDuringTheHandshake_IsInvalidParameter() =>
        Assert.AreEqual(InvalidParameter, TlsFailureMessages.SchannelSslConnectError(EmptyRequest(), TlsVersion.SystemDefault));

    private static async Task AssertReadFailsAsync(IOException failure, CurlExitCode exitCode, string message, bool insideTlsTunnel = false)
    {
        FakeConnection plaintext = new() { IsSecure = insideTlsTunnel };
        RecordingTransferEvents events = new();
        await using ThrowingSslStream sslStream = new(failure);
        SslStreamConnection connection = new(sslStream, new ConnectionStream(plaintext), plaintext, null, string.Empty, matchesOpenSslBuild: false)
        {
            MatchesSchannelBuild = true,
            TicketEvents = events,
        };

        MissingCloseNotifyException thrown = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(
            async () => await connection.ReadAsync(new byte[8], CancellationToken.None));

        Assert.AreEqual(message, thrown.Message);
        Assert.AreEqual(exitCode, thrown.ExitCode);
        CollectionAssert.AreEqual(new[] { message }, events.Info);
    }

    private sealed class ThrowingSslStream(IOException failure) : SslStream(new MemoryStream())
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => ValueTask.FromException<int>(failure);
    }
}
