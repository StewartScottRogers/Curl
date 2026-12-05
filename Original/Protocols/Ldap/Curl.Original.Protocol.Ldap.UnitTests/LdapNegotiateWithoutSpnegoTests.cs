using System.Text;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins <c>--negotiate -u</c> against a server that does not offer <c>GSS-SPNEGO</c> (BL-6392, STD-280), measured with
/// curl 8.23.0 (<c>C:\Windows\System32\curl.exe</c>, WinLDAP) against a minimal LDAPv3 mock on 2026-12-05: WinLDAP binds with
/// the first of <c>DIGEST-MD5</c>, <c>GSSAPI</c> it is offered, else with the Sicily NTLM bind (tag <c>0x8a</c>), and makes
/// each bind twice, each time after its own rootDSE reads. No real OpenLDAP 2.6 server was available: its
/// <c>Invalid DN Syntax</c> answer to a Sicily bind is what the finding saw, and the Sicily fallback this pins is the cause.
/// </summary>
public sealed partial class LdapAuthenticatedBindNegotiateTests
{
    [TestMethod]
    public async Task ExecuteAsync_NegotiateServerOffersOnlyGssapi_SendsTwoGssapiBindsAndNoDigestMd5()
    {
        var tokens = new FakeLogonTokenSource(2, "4e 54 4c 4d");

        (TransferResult result, byte[] sent) = await RunAsync(
            HttpAuthSchemes.Negotiate,
            tokens,
            Done(1),
            MechanismsEntryOf(2, "GSSAPI"),
            Done(2),
            BindReplyWithCode(3, 0x31),
            Done(4),
            MechanismsEntryOf(5, "GSSAPI"),
            Done(5),
            BindReplyWithCode(6, 0x31));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Invalid Credentials"), result);
        Assert.AreEqual(2, CountOf(sent, "GSSAPI"u8.ToArray()));
        Assert.AreEqual(0, CountOf(sent, "DIGEST-MD5"u8.ToArray()));
        Assert.AreEqual(0, CountOf(sent, SicilyNegotiateTag));
        CollectionAssert.AreEqual(new[] { (LdapLogonPackage.Negotiate, "ldap/127.0.0.1"), (LdapLogonPackage.Negotiate, "ldap/127.0.0.1") }, tokens.Starts.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_NegotiateServerOffersGssapiBesidePlain_SendsGssapiBinds()
    {
        (TransferResult result, byte[] sent) = await RunAsync(
            HttpAuthSchemes.Negotiate,
            new FakeLogonTokenSource(2, "4e 54 4c 4d"),
            Done(1),
            MechanismsEntryOf(2, "GSSAPI", "PLAIN"),
            Done(2),
            BindReplyWithCode(3, 0x31),
            Done(4),
            MechanismsEntryOf(5, "GSSAPI", "PLAIN"),
            Done(5),
            BindReplyWithCode(6, 0x31));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Invalid Credentials"), result);
        Assert.AreEqual(2, CountOf(sent, "GSSAPI"u8.ToArray()));
        Assert.AreEqual(0, CountOf(sent, SicilyNegotiateTag));
    }

    [TestMethod]
    public async Task ExecuteAsync_NegotiateServerOffersOnlyPlain_SendsTwoSicilyBinds()
    {
        (TransferResult result, byte[] sent) = await RunAsync(
            HttpAuthSchemes.Negotiate,
            new FakeLogonTokenSource(1),
            Done(1),
            MechanismsEntryOf(2, "PLAIN"),
            Done(2),
            Done(3),
            BindReplyWithCode(4, 0x31),
            Done(5),
            MechanismsEntryOf(6, "PLAIN"),
            Done(6),
            Done(7),
            BindReplyWithCode(8, 0x31));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Invalid Credentials"), result);
        Assert.AreEqual(2, CountOf(sent, SicilyNegotiateTag));
        Assert.AreEqual(0, CountOf(sent, "DIGEST-MD5"u8.ToArray()));
        Assert.AreEqual(0, CountOf(sent, "GSSAPI"u8.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_NegotiateServerOffersDigestMd5BesideGssapi_PrefersDigestMd5()
    {
        (_, byte[] sent) = await RunAsync(
            HttpAuthSchemes.Negotiate,
            new FakeLogonTokenSource(1),
            Done(1),
            MechanismsEntryOf(2, "GSSAPI", "DIGEST-MD5"),
            Done(2),
            Done(3),
            MechanismsEntryOf(4, "GSSAPI", "DIGEST-MD5"),
            Done(4),
            Challenge(5, "nonce=\"abc\",qop=\"auth\""));

        Assert.AreEqual(1, CountOf(sent, "DIGEST-MD5"u8.ToArray()));
        Assert.AreEqual(0, CountOf(sent, "GSSAPI"u8.ToArray()));
    }

    private static string BindReplyWithCode(int id, int resultCode) => $"30 0c 02 01 {id:x2} 61 07 0a 01 {resultCode:x2} 04 00 04 00";

    /// <summary>A rootDSE entry whose <c>supportedSASLMechanisms</c> are <paramref name="mechanisms" />.</summary>
    private static string MechanismsEntryOf(int id, params string[] mechanisms)
    {
        byte[] name = Encoding.ASCII.GetBytes("supportedSASLMechanisms");
        string values = string.Concat(mechanisms.Select(mechanism => $"04 {mechanism.Length:x2} {Convert.ToHexString(Encoding.ASCII.GetBytes(mechanism))} "));
        int valuesLength = mechanisms.Sum(mechanism => 2 + mechanism.Length);
        int attribute = 2 + name.Length + 2 + valuesLength;
        int entry = 2 + 2 + attribute + 2;
        return $"30 {3 + 2 + entry:x2} 02 01 {id:x2} 64 {entry:x2} 04 00 30 {2 + attribute:x2} 30 {attribute:x2} 04 {name.Length:x2} {Convert.ToHexString(name)} 31 {valuesLength:x2} {values.Trim()}";
    }
}
