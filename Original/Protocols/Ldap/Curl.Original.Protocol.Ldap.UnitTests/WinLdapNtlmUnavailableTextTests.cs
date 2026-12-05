using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins WinLDAP's text for <c>-u</c> with <c>--ntlm</c> against a server that closes on the Sicily NTLM
/// bind, as Samba AD does: <c>Unavailable</c>, not <c>Timeout</c> (STD-256, BL-6216).
/// </summary>
[TestClass]
public sealed class WinLdapNtlmUnavailableTextTests
{
    private const string NotABindResponse = "30 0c 02 01 01 65 07 0a 01 00 04 00 04 00";

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesOnTheSicilyNtlmBind_FailsWith38Unavailable()
    {
        TransferResult result = await RunNtlmAsync();

        Assert.AreEqual(Expected("Unavailable"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerAnswersTheSicilyNtlmBindWithNoBindResponse_FailsWith38Timeout()
    {
        TransferResult result = await RunNtlmAsync(NotABindResponse);

        Assert.AreEqual(Expected("Timeout"), result);
    }

    private static TransferResult Expected(string text) =>
        TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind " + text);

    private static async Task<TransferResult> RunNtlmAsync(params string[] replies)
    {
        var connection = new ScriptedConnection([.. replies.Select(Hex.Bytes)]);
        var handler = new LdapProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), LdapDialect.WinLdap, new FakeLogonTokenSource(2));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ldap://127.0.0.1:18389/dc=example"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("cn=u,dc=x", "secret"),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Ntlm },
        };

        return await handler.ExecuteAsync(context);
    }
}
