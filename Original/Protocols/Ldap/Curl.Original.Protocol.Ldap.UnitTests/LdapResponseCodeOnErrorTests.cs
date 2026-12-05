using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins <c>%{response_code}</c> for an LDAP transfer (BL-6215, STD-255). curl 8.23.0's
/// <c>lib/openldap.c</c> stores every LDAP result code it parses - each bind, StartTLS and SASL
/// reply and the search's SearchResultDone - in <c>data->info.httpcode</c>, so a failed search
/// prints <c>032</c> (noSuchObject) and a refused bind <c>049</c>; <c>lib/ldap.c</c> (the WinLDAP
/// build) never sets it, so the Windows build prints <c>000</c>. Both dialects are pinned on every
/// operating system, since the dialect is a constructor argument.
/// </summary>
[TestClass]
public sealed class LdapResponseCodeOnErrorTests
{
    private const string BindSuccess1 = "30 0c 02 01 01 61 07 0a 01 00 04 00 04 00";

    private const string BindInvalidCredentials1 = "30 0c 02 01 01 61 07 0a 01 31 04 00 04 00";

    private const string BindProtocolError1 = "30 0c 02 01 01 61 07 0a 01 02 04 00 04 00";

    private const string BindInvalidCredentials2 = "30 0c 02 01 02 61 07 0a 01 31 04 00 04 00";

    private const string BindUnwillingToPerform1 = "30 0c 02 01 01 61 07 0a 01 35 04 00 04 00";

    private const string SearchDoneNoSuchObject2 = "30 0c 02 01 02 65 07 0a 01 20 04 00 04 00";

    private const string SearchDoneReferral2 = "30 0c 02 01 02 65 07 0a 01 0a 04 00 04 00";

    private const string SearchDoneSizeLimitExceeded2 = "30 0c 02 01 02 65 07 0a 01 04 04 00 04 00";

    private const string SearchDoneSuccess2 = "30 0c 02 01 02 65 07 0a 01 00 04 00 04 00";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapSearchAnswersNoSuchObject_Exits39WithResponseCode32()
    {
        TransferResult result = await RunAsync(LdapDialect.OpenLdap, BindSuccess1, SearchDoneNoSuchObject2);

        Diagnostics.Assert("exit code", CurlExitCode.LdapSearchFailed, result.ExitCode);
        Diagnostics.Assert("response code", 32, result.Report?.ResponseCode);
        Assert.AreEqual(CurlExitCode.LdapSearchFailed, result.ExitCode);
        Assert.AreEqual(32, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapSearchAnswersReferral_Exits39WithResponseCode10()
    {
        TransferResult result = await RunAsync(LdapDialect.OpenLdap, BindSuccess1, SearchDoneReferral2);

        Assert.AreEqual(CurlExitCode.LdapSearchFailed, result.ExitCode);
        Assert.AreEqual(10, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapBindAnswersInvalidCredentials_Exits67WithResponseCode49()
    {
        TransferResult result = await RunAsync(LdapDialect.OpenLdap, BindInvalidCredentials1);

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual(49, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapBindAnswersACodeItDoesNotMap_Exits38WithThatResponseCode()
    {
        TransferResult result = await RunAsync(LdapDialect.OpenLdap, BindUnwillingToPerform1);

        Assert.AreEqual(CurlExitCode.LdapCannotBind, result.ExitCode);
        Assert.AreEqual(53, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapVersion2RetryIsRefused_ReportsTheRetrysCode()
    {
        TransferResult result = await RunAsync(LdapDialect.OpenLdap, BindProtocolError1, BindInvalidCredentials2);

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual(49, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapSearchExceedsTheSizeLimit_SucceedsWithResponseCode4()
    {
        TransferResult result = await RunAsync(LdapDialect.OpenLdap, BindSuccess1, SearchDoneSizeLimitExceeded2);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(4, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenLdapSearchSucceeds_ReportsNoResponseCode()
    {
        TransferResult result = await RunAsync(LdapDialect.OpenLdap, BindSuccess1, SearchDoneSuccess2);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNull(result.Report);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapSearchAnswersNoSuchObject_Exits39WithNoResponseCode()
    {
        TransferResult result = await RunAsync(LdapDialect.WinLdap, BindSuccess1, SearchDoneNoSuchObject2);

        Assert.AreEqual(CurlExitCode.LdapSearchFailed, result.ExitCode);
        Assert.IsNull(result.Report);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapSearchExceedsTheSizeLimit_SucceedsWithNoResponseCode()
    {
        TransferResult result = await RunAsync(LdapDialect.WinLdap, BindSuccess1, SearchDoneSizeLimitExceeded2);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsNull(result.Report);
    }

    private async Task<TransferResult> RunAsync(LdapDialect dialect, params string[] replies)
    {
        var connection = new ScriptedConnection([.. replies.Select(Hex.Bytes)]);
        var handler = new LdapProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), dialect);
        Diagnostics.Arrange("dialect", dialect);
        Diagnostics.Arrange("replies", string.Join(" | ", replies));

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("ldap://127.0.0.1:18389/dc=example"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("cn=u,dc=x", "secret"),
        });

        Diagnostics.Act("result", result);
        return result;
    }
}
