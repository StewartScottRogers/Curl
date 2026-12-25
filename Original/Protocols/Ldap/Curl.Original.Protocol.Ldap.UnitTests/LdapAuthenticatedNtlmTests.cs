using System.Net;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins the Sicily NTLM challenge answer of the LDAP <c>--negotiate</c> bind, which WinLDAP falls back to when the
/// server offers no SASL mechanism (BL-4990). curl 8.24.0 has no <c>--ntlm</c> bind of its own (BL-6743), so the
/// only way to it is <c>--negotiate</c>, after the two rootDSE reads and the third that precede the bind.
/// </summary>
[TestClass]
public sealed class LdapAuthenticatedNtlmTests
{
    /// <summary>A NTLMSSP challenge (type 2) with no target name, no extended session security and server challenge 01..08.</summary>
    private const string ChallengeMessage = "4e544c4d53535000 02000000 0000 0000 20000000 00000000 0102030405060708 0000000000000000";

    [TestMethod]
    public async Task ExecuteAsync_ChallengeAnswered_SendsTheSicilyResponseWithTag0x8bAndNoPassword()
    {
        (TransferResult result, byte[] sent) = await RunAsync([.. Attempt(1, ChallengeReply(4), Reply(5, 0x61)), Reply(6, 0x65)]);

        Assert.AreEqual(TransferResult.Success(0), result);
        Assert.AreEqual(2, CountOf(sent, "NTLMSSP\0"u8.ToArray()));
        Assert.IsTrue(Contains(sent, [0x04, 0x00, 0x8b]));
        Assert.IsFalse(Contains(sent, "secret"u8.ToArray()));
        Assert.IsTrue(Contains(sent, [3, 0, 0, 0]));
    }

    [TestMethod]
    public async Task ExecuteAsync_ResponseRefused_FailsWith38WithTheServersResultAfterTheRetry()
    {
        (TransferResult result, _) = await RunAsync([.. Attempt(1, ChallengeReply(4), BindInvalidCredentials(5)), .. Attempt(6, ChallengeReply(9), BindInvalidCredentials(10))]);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Invalid Credentials"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_ChallengeIsNotNtlm_FailsWith38LocalError()
    {
        string notNtlm = "0102030405060708090a0b0c0d0e0f1011121314151617181920212223242526";

        (TransferResult result, _) = await RunAsync([.. Attempt(1, ChallengeReply(4, notNtlm), null), .. Attempt(5, ChallengeReply(8, notNtlm), null)]);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Local Error"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_UserNameTooLongForTheMessage_FailsWith38LocalError()
    {
        (TransferResult result, _) = await RunAsync("cn=" + new string('u', 2000), [.. Attempt(1, ChallengeReply(4), null), .. Attempt(5, ChallengeReply(8), null)]);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Local Error"), result);
    }

    /// <summary>
    /// One <c>--negotiate</c> attempt against a server that offers no SASL mechanism: the three rootDSE reads (ids
    /// <paramref name="first" /> to <paramref name="first" /> + 2), the Sicily challenge, and the answer to the response when there is one.
    /// </summary>
    private static string[] Attempt(int first, string challenge, string? answer) =>
        [Reply(first, 0x65), Reply(first + 1, 0x65), Reply(first + 2, 0x65), challenge, .. answer is null ? Array.Empty<string>() : [answer]];

    private static string Reply(int id, int operation) => $"30 0c 02 01 {id:x2} {operation:x2} 07 0a 01 00 04 00 04 00";

    private static string BindInvalidCredentials(int id) => $"30 0c 02 01 {id:x2} 61 07 0a 01 31 04 00 04 00";

    private static string ChallengeReply(int id, string? message = null)
    {
        byte[] challenge = Hex.Bytes(message ?? ChallengeMessage);
        return $"30 {(challenge.Length + 12):x2} 02 01 {id:x2} 61 {(challenge.Length + 7):x2} 0a 01 00 04 {challenge.Length:x2} {Convert.ToHexString(challenge)} 04 00";
    }

    private static bool Contains(byte[] haystack, byte[] needle) => CountOf(haystack, needle) > 0;

    private static int CountOf(byte[] haystack, byte[] needle)
    {
        int count = 0;
        for (int i = 0; i + needle.Length <= haystack.Length; i++)
        {
            count += haystack.AsSpan(i, needle.Length).SequenceEqual(needle) ? 1 : 0;
        }

        return count;
    }

    private static async Task<(TransferResult Result, byte[] Sent)> RunAsync(string[] replies) => await RunAsync("cn=u,dc=x", replies);

    private static async Task<(TransferResult Result, byte[] Sent)> RunAsync(string userName, string[] replies)
    {
        var connection = new ScriptedConnection([.. replies.Select(Hex.Bytes)]);
        var handler = new LdapProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), LdapDialect.WinLdap, new FakeLogonTokenSource(2));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ldap://127.0.0.1:18389/dc=example"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential(userName, "secret"),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Negotiate },
        };

        TransferResult result = await handler.ExecuteAsync(context);

        return (result, connection.Sent);
    }
}
