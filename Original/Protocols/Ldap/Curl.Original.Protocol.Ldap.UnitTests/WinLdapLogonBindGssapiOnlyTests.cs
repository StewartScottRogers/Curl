using Curl.Original.Protocol.Ldap.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Pins that the WinLDAP dialect's bind without <c>-u</c> never sends the logged-on user's NTLMv2
/// response (the Sicily bind) to a server that offers SASL <c>GSSAPI</c> (BL-6206, STD-246).
/// </summary>
public sealed partial class LdapProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_WinLdapWithoutUserServerOffersOnlyGssapi_SendsGssapiBindsAndNoSicilyNtlm()
    {
        var tokens = new FakeLogonTokenSource(2, NtlmNegotiate, NtlmAuthenticate);

        (TransferResult result, byte[] sent) = await RunLogonAsync(
            tokens,
            Done(1),
            GssapiOnlyMechanismsEntry(2),
            Done(2),
            BindReply(3, 0x31),
            Done(4),
            GssapiOnlyMechanismsEntry(5),
            Done(5),
            BindReply(6, 0x31));

        TransferResult expected = TransferResult.Failure(CurlExitCode.LdapCannotBind, "LDAP local: bind via ldap_win_bind Invalid Credentials");
        Diagnostics.Assert("result", expected, result);
        Assert.AreEqual(expected, result);
        CollectionAssert.AreEqual(
            Hex.Bytes(Join(CapabilitiesSearch(1), MechanismsSearch(2), GssapiBind(3), CapabilitiesSearch(4), MechanismsSearch(5), GssapiBind(6), Unbind(7))),
            sent);
    }

    private static string GssapiBind(int id) =>
        $"30 84 00 00 00 5e 02 01 {id:x2} 60 84 00 00 00 55 02 01 03 04 00 a3 84 00 00 00 4a 04 06 47 53 53 41 50 49 04 40 {NtlmNegotiate}";

    private static string GssapiOnlyMechanismsEntry(int id) =>
        $"30 2e 02 01 {id:x2} 64 29 04 00 30 25 30 23 04 17 73 75 70 70 6f 72 74 65 64 53 41 53 4c 4d 65 63 68 61 6e 69 73 6d 73 31 08 04 06 47 53 53 41 50 49";

}
