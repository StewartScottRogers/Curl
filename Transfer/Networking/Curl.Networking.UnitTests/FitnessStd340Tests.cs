using System.ComponentModel;
using System.Security.Authentication;

namespace Curl.Networking;

/// <summary>
/// STD-340 (BL-6495): with <c>-k</c> on the Schannel build a security status SslStream returned was printed
/// with upper-case hex, and <c>SEC_I_CONTEXT_EXPIRED</c> (a warning <c>close_notify</c> during the handshake)
/// was "Unknown error". Each expectation is what <c>C:\Windows\System32\curl.exe</c> 8.23.0 printed against a
/// server that read the ClientHello, sent one alert record and closed. The status texts are given to the
/// exception here, so these tests run on every platform.
/// </summary>
[TestClass]
public sealed class FitnessStd340Tests
{
    private const string HandshakePrefix = "schannel: next InitializeSecurityContext failed: ";

    private const string ReadPrefix = "schannel: failed to read data from server: ";

    private const string LogonDenied = "SEC_E_LOGON_DENIED (0x8009030c) - The logon attempt failed";

    private const string ContextExpired = "SEC_I_CONTEXT_EXPIRED (0x00090317) - The context has expired and can no longer be used.";

    [TestMethod]
    [DataRow(unchecked((int)0x8009030C), LogonDenied)]
    [DataRow(0x00090317, ContextExpired)]
    public void SchannelSslConnectError_StatusFromAReceivedAlert_IsCurlsLowerCaseNamedLine(int status, string expectedTail)
    {
        var exception = new AuthenticationException("Authentication failed, see inner exception.", new Win32Exception(status, SystemText(expectedTail)));

        var message = TlsFailureMessages.SchannelSslConnectError(exception);

        Assert.AreEqual(HandshakePrefix + expectedTail, message);
    }

    [TestMethod]
    [DataRow(unchecked((int)0x8009030C), LogonDenied)]
    [DataRow(0x00090317, ContextExpired)]
    public void AlertReadFailure_SchannelStatus_IsCurlsLowerCaseNamedLine(int status, string expectedTail)
    {
        var failure = new IOException("read failed", new Win32Exception(status, SystemText(expectedTail)));

        var message = TlsFailureMessages.AlertReadFailure(failure, matchesSchannelBuild: true, presentedClientCertificate: false);

        Assert.AreEqual(ReadPrefix + expectedTail, message);
    }

    [TestMethod]
    public void SchannelSslConnectError_UnnamedStatusWithHexLetters_IsUnknownErrorInLowerCaseHex()
    {
        var exception = new AuthenticationException("failed", new Win32Exception(unchecked((int)0x8009035D), "Some status."));

        var message = TlsFailureMessages.SchannelSslConnectError(exception);

        Assert.AreEqual(HandshakePrefix + "Unknown error (0x8009035d) - Some status.", message);
    }

    private static string SystemText(string expectedTail) => expectedTail[(expectedTail.IndexOf(" - ", StringComparison.Ordinal) + 3)..];
}
