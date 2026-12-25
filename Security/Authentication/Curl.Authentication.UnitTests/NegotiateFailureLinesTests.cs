using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins <see cref="NegotiateFailureLines" />: the line each platform curl writes when a
/// Negotiate context makes no token, the no-credentials pair as measured (ADR-0176, ADR-0231).
/// </summary>
[TestClass]
public sealed class NegotiateFailureLinesTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(SecurityContextStatus.NoCredentials, "InitializeSecurityContext failed: SEC_E_NO_CREDENTIALS (0x8009030e) - No credentials are available in the security package")]
    [DataRow(SecurityContextStatus.NoMechanism, "InitializeSecurityContext failed: SEC_E_SECPKG_NOT_FOUND (0x80090305) - The requested security package does not exist")]
    [DataRow(SecurityContextStatus.Refused, "InitializeSecurityContext failed: SEC_E_LOGON_DENIED (0x8009030c) - The logon attempt failed")]
    [DataRow(SecurityContextStatus.MalformedToken, "InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid")]
    public void For_SspiWording_NamesTheSspiStatus(SecurityContextStatus status, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("status", status);
        diagnostics.Arrange("words as SSPI", true);

        string line = NegotiateFailureLines.For(status, wordsAsSspi: true);

        diagnostics.Act("line", line);
        diagnostics.Diff("line", expected, line);
        Assert.AreEqual(expected, NegotiateFailureLines.For(status, wordsAsSspi: true));
    }

    [TestMethod]
    [DataRow(SecurityContextStatus.NoCredentials, "gss_init_sec_context() failed: No credentials were supplied, or the credentials were unavailable or inaccessible. SPNEGO cannot find mechanisms to negotiate. ")]
    [DataRow(SecurityContextStatus.NoMechanism, "gss_init_sec_context() failed: An unsupported mechanism was requested. SPNEGO failed to negotiate a mechanism. ")]
    [DataRow(SecurityContextStatus.Refused, "gss_init_sec_context() failed: Unspecified GSS failure.  Minor code may provide more information. ")]
    [DataRow(SecurityContextStatus.MalformedToken, "gss_init_sec_context() failed: Invalid token was supplied. ")]
    public void For_GssApiWording_GivesTheGssApiMessages(SecurityContextStatus status, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("status", status);
        diagnostics.Arrange("words as SSPI", false);

        string line = NegotiateFailureLines.For(status, wordsAsSspi: false);

        diagnostics.Act("line", line);
        diagnostics.Diff("line", expected, line);
        Assert.AreEqual(expected, NegotiateFailureLines.For(status, wordsAsSspi: false));
    }

    // STD-452, measured with curl 8.23.0 and MIT krb5 1.22.3: KRB5CCNAME=FILE:/tmp/none, and --service-name bogus.
    [TestMethod]
    [DataRow(
        SecurityContextStatus.NoCredentials,
        "No Kerberos credentials available (default cache: FILE:/tmp/none)",
        "gss_acquire_cred() failed: No credentials were supplied, or the credentials were unavailable or inaccessible. No Kerberos credentials available (default cache: FILE:/tmp/none). ",
        DisplayName = "No cache: gss_acquire_cred's line")]
    [DataRow(
        SecurityContextStatus.Refused,
        "Server bogus/web.test.local@TEST.LOCAL not found in Kerberos database",
        "gss_init_sec_context() failed: Server bogus/web.test.local@TEST.LOCAL not found in Kerberos database. ",
        DisplayName = "Unknown service: the minor message alone")]
    public void For_GssApiWordingWithMechanismMessage_GivesCurl823sLine(SecurityContextStatus status, string mechanismMessage, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("status", status);
        diagnostics.Arrange("mechanism message", mechanismMessage);

        string line = NegotiateFailureLines.For(status, wordsAsSspi: false, mechanismMessage);

        diagnostics.Act("line", line);
        Assert.AreEqual(expected, line);
    }

    [TestMethod]
    public void For_SspiWordingWithMechanismMessage_KeepsTheSspiStatus()
    {
        string line = NegotiateFailureLines.For(SecurityContextStatus.NoCredentials, wordsAsSspi: true, "No Kerberos credentials available (default cache: FILE:/tmp/none)");

        Assert.AreEqual(NegotiateFailureLines.For(SecurityContextStatus.NoCredentials, wordsAsSspi: true), line);
    }
}
