using System.Text;
using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins the WinLDAP dialect's bind without <c>-u</c> against curl 8.23.0 (<c>C:\Windows\System32\curl.exe</c>) on a
/// minimal LDAPv3 mock that logged every bind (BL-6391, STD-279, measured 2026-12-05): a server that offers
/// <c>DIGEST-MD5</c> and no <c>GSS-SPNEGO</c> gets no bind and <c>Invalid Credentials</c> after two pairs of rootDSE reads
/// for each of the two attempts; a server that offers <c>GSSAPI</c> without <c>DIGEST-MD5</c> gets <c>GSSAPI</c> binds
/// beside other mechanisms too. A server of the real directory (OpenDJ) was not available; the finding's OpenDJ repro
/// offers <c>DIGEST-MD5</c> beside <c>GSSAPI</c>, which the mock covers.
/// </summary>
public sealed partial class LdapProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_WinLdapWithoutUserServerOffersGssapiPlainAndDigestMd5_SendsNoBindAndFailsWithInvalidCredentials()
    {
        (TransferResult result, byte[] sent) = await RunLogonAsync(
            new FakeLogonTokenSource(2, NtlmNegotiate, NtlmAuthenticate),
            Done(1),
            MechanismsEntryOf(2, "GSSAPI", "PLAIN", "DIGEST-MD5"),
            Done(2),
            Done(3),
            MechanismsEntryOf(4, "GSSAPI", "PLAIN", "DIGEST-MD5"),
            Done(4),
            Done(5),
            MechanismsEntryOf(6, "GSSAPI", "PLAIN", "DIGEST-MD5"),
            Done(6),
            Done(7),
            MechanismsEntryOf(8, "GSSAPI", "PLAIN", "DIGEST-MD5"),
            Done(8));

        TransferResult expected = TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Invalid Credentials");
        Diagnostics.Assert("result", expected, result);
        Assert.AreEqual(expected, result);
        CollectionAssert.AreEqual(
            Hex.Bytes(Join(CapabilitiesSearch(1), MechanismsSearch(2), CapabilitiesSearch(3), MechanismsSearch(4), CapabilitiesSearch(5), MechanismsSearch(6), CapabilitiesSearch(7), MechanismsSearch(8), Unbind(9))),
            sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapWithoutUserServerOffersOnlyDigestMd5_SendsNoBindAndFailsWithInvalidCredentials()
    {
        (TransferResult result, byte[] sent) = await RunLogonAsync(
            new FakeLogonTokenSource(2, NtlmNegotiate, NtlmAuthenticate),
            Done(1),
            MechanismsEntryOf(2, "DIGEST-MD5"),
            Done(2),
            Done(3),
            MechanismsEntryOf(4, "DIGEST-MD5"),
            Done(4),
            Done(5),
            MechanismsEntryOf(6, "DIGEST-MD5"),
            Done(6),
            Done(7),
            MechanismsEntryOf(8, "DIGEST-MD5"),
            Done(8));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Invalid Credentials"), result);
        CollectionAssert.AreEqual(
            Hex.Bytes(Join(CapabilitiesSearch(1), MechanismsSearch(2), CapabilitiesSearch(3), MechanismsSearch(4), CapabilitiesSearch(5), MechanismsSearch(6), CapabilitiesSearch(7), MechanismsSearch(8), Unbind(9))),
            sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapWithoutUserServerOffersGssapiAndPlain_SendsGssapiBinds()
    {
        (TransferResult result, byte[] sent) = await RunLogonAsync(
            new FakeLogonTokenSource(2, NtlmNegotiate, NtlmAuthenticate),
            Done(1),
            MechanismsEntryOf(2, "GSSAPI", "PLAIN"),
            Done(2),
            BindReply(3, 0x31),
            Done(4),
            MechanismsEntryOf(5, "GSSAPI", "PLAIN"),
            Done(5),
            BindReply(6, 0x31));

        TransferResult expected = TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Invalid Credentials");
        Assert.AreEqual(expected, result);
        CollectionAssert.AreEqual(
            Hex.Bytes(Join(CapabilitiesSearch(1), MechanismsSearch(2), GssapiBind(3), CapabilitiesSearch(4), MechanismsSearch(5), GssapiBind(6), Unbind(7))),
            sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapWithoutUserServerClosesDuringTheDigestMd5Rereads_FailsWithUnavailable()
    {
        (TransferResult result, _) = await RunLogonAsync(
            new FakeLogonTokenSource(2, NtlmNegotiate, NtlmAuthenticate),
            Done(1),
            MechanismsEntryOf(2, "DIGEST-MD5"),
            Done(2),
            Done(3));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Unavailable"), result);
    }

    [TestMethod]
    public async Task ExecuteAsync_WinLdapWithoutUserServerClosesBeforeTheDigestMd5CapabilitiesReread_FailsWithUnavailable()
    {
        (TransferResult result, _) = await RunLogonAsync(
            new FakeLogonTokenSource(2, NtlmNegotiate, NtlmAuthenticate),
            Done(1),
            MechanismsEntryOf(2, "DIGEST-MD5"),
            Done(2));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Unavailable"), result);
    }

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
