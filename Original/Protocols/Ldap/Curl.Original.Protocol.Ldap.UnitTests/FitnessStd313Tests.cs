using System.Net;
using System.Text;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins the Windows <c>--digest -u</c> bind to curl 8.23.0's measured sequence (fitness finding STD-313): two rootDSE reads, the
/// DIGEST-MD5 bind, then the same again when the bind failed, the failure text being <c>Local Error</c> for a challenge it cannot answer.
/// </summary>
[TestClass]
public sealed class FitnessStd313Tests
{
    private static readonly byte[] Capabilities = "supportedCapabilities"u8.ToArray();

    private static readonly byte[] Mechanisms = "supportedSASLMechanisms"u8.ToArray();

    private static readonly byte[] DigestMd5 = "DIGEST-MD5"u8.ToArray();

    [TestMethod]
    public async Task ExecuteAsync_DigestAgainstAnAuthOnlyServer_ReadsTheRootDseBeforeEachOfTwoBindsAndFailsWithLocalError()
    {
        (TransferResult result, byte[] sent) = await RunAsync(RootDseDone(1), RootDseDone(2), Challenge(3), RootDseDone(4), RootDseDone(5), Challenge(6));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Local Error"), result);
        int[] caps = IndexesOf(sent, Capabilities);
        int[] mechs = IndexesOf(sent, Mechanisms);
        int[] binds = IndexesOf(sent, DigestMd5);
        Assert.AreEqual(2, caps.Length);
        Assert.AreEqual(2, mechs.Length);
        Assert.AreEqual(2, binds.Length);
        Assert.IsTrue(caps[0] < mechs[0] && mechs[0] < binds[0] && binds[0] < caps[1] && caps[1] < mechs[1] && mechs[1] < binds[1], "Each bind follows its own rootDSE reads.");
    }

    [TestMethod]
    public async Task ExecuteAsync_DigestServerClosesWhileTheSecondAttemptReadsTheRootDse_FailsWithServerDown()
    {
        (TransferResult result, _) = await RunAsync(RootDseDone(1), RootDseDone(2), Challenge(3));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Server Down"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_DigestServerClosesWhileTheFirstAttemptReadsTheRootDse_FailsWithTimeout()
    {
        (TransferResult result, _) = await RunAsync(RootDseDone(1));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Timeout"), result);
    }

    private static int[] IndexesOf(byte[] haystack, byte[] needle)
    {
        var found = new List<int>();
        for (int i = 0; i + needle.Length <= haystack.Length; i++)
        {
            if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle))
            {
                found.Add(i);
            }
        }

        return [.. found];
    }

    private static string RootDseDone(int id) => $"30 0c 02 01 {id:x2} 65 07 0a 01 00 04 00 04 00";

    private static string Challenge(int id)
    {
        byte[] text = Encoding.ASCII.GetBytes("realm=\"mock\",nonce=\"OA6MG9tEQGm2hh\",qop=\"auth\",charset=utf-8,algorithm=md5-sess");
        return $"30 {text.Length + 14:x2} 02 01 {id:x2} 61 {text.Length + 9:x2} 0a 01 0e 04 00 04 00 87 {text.Length:x2} {Convert.ToHexString(text)}";
    }

    private static async Task<(TransferResult Result, byte[] Sent)> RunAsync(params string[] replies)
    {
        var connection = new ScriptedConnection([.. replies.Select(Hex.Bytes)]);
        var handler = new LdapProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), LdapDialect.WinLdap, new FakeLogonTokenSource(2));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ldap://127.0.0.1:21200/dc=mock??base"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("bob", "secret"),
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Digest },
        };

        return (await handler.ExecuteAsync(context), connection.Sent);
    }
}
