using Curl.Kerberos;
using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Pins fitness finding STD-332: off Windows <c>--delegation policy</c> reached the system GSS-API
/// route, which cannot ask it and so sent no delegation, never the hand-built route that reads the
/// service ticket's ok-as-delegate flag (ADR-1554). Also pins the ok-as-delegate bit as it
/// arrives in a TGS-REP's <c>EncKDCRepPart</c>, from DER bytes.
/// </summary>
[TestClass]
public sealed class FitnessStd332Tests
{
    private static readonly SecurityContextRequest Negotiate = new(SecurityMechanism.Negotiate, "HTTP", "server.example.test");

    [TestMethod]
    [DataRow(SecurityMechanism.Negotiate)]
    [DataRow(SecurityMechanism.Kerberos)]
    public void Create_PolicyOffWindows_UsesTheHandBuiltRouteWithoutCredentials(SecurityMechanism mechanism)
    {
        ScriptedSecurityContextFactory system = new();
        ScriptedSecurityContextFactory handBuilt = new(new ScriptedSecurityContext());
        SecurityContextRequest request = Negotiate with { Mechanism = mechanism, Delegation = SecurityDelegation.Policy, UserName = "alice", Password = "pw", Domain = "EXAMPLE" };

        using ISecurityContext context = new RoutingSecurityContextFactory(isWindows: false, system, handBuilt).Create(request);

        Assert.IsEmpty(system.Requests);
        Assert.AreEqual(Negotiate with { Mechanism = mechanism, Delegation = SecurityDelegation.Policy }, handBuilt.Requests.Single());
    }

    [TestMethod]
    [DataRow(SecurityDelegation.Always)]
    [DataRow(SecurityDelegation.None)]
    public void Create_AlwaysOrNoneOffWindows_StillUsesTheSystemRoute(SecurityDelegation delegation)
    {
        ScriptedSecurityContextFactory system = new(new ScriptedSecurityContext());
        ScriptedSecurityContextFactory handBuilt = new();

        using ISecurityContext context = new RoutingSecurityContextFactory(isWindows: false, system, handBuilt).Create(Negotiate with { Delegation = delegation });

        Assert.AreEqual(Negotiate with { Delegation = delegation }, system.Requests.Single());
        Assert.IsEmpty(handBuilt.Requests);
    }

    [TestMethod]
    public void Decode_EncTgsRepPartWithFlagsBitString00000400_HasOkAsDelegateAndNotForwardable()
    {
        // RFC 4120 bit 13 is 0x04 of the second octet; a KDC sends all 32 bits, no unused ones.
        byte[] flagsField = [0xA4, 0x07, 0x03, 0x05, 0x00, 0x00, 0x04, 0x00, 0x00];
        byte[] encoded = EncodedPartWith(KerberosTicketFlags.OkAsDelegate);

        Assert.IsGreaterThanOrEqualTo(0, encoded.AsSpan().IndexOf(flagsField), "The encoding holds the flags field the KDC would send.");
        using KerberosEncryptedKdcReplyPart part = KerberosEncryptedKdcReplyPart.Decode(encoded);
        Assert.AreEqual(KerberosTicketFlags.OkAsDelegate, part.Flags);
        Assert.IsFalse(part.Flags.HasFlag(KerberosTicketFlags.Forwardable));
    }

    [TestMethod]
    public void Decode_EncTgsRepPartWithFlagsBitStringEndingAtBit13_HasForwardableAndOkAsDelegate()
    {
        // A named-bit encoder trims trailing zero bits: forwardable (bit 1) and ok-as-delegate (bit 13) end in octet 2 with 2 unused bits.
        byte[] full = EncodedPartWith(KerberosTicketFlags.Forwardable | KerberosTicketFlags.OkAsDelegate);
        byte[] untrimmed = [0xA4, 0x07, 0x03, 0x05, 0x00, 0x40, 0x04, 0x00, 0x00];
        byte[] trimmed = [0xA4, 0x05, 0x03, 0x03, 0x02, 0x40, 0x04];
        int at = full.AsSpan().IndexOf(untrimmed);
        Assert.IsGreaterThanOrEqualTo(0, at);
        byte[] rewritten = [.. full[..at], .. trimmed, .. full[(at + untrimmed.Length)..]];
        int shrink = untrimmed.Length - trimmed.Length;
        // [APPLICATION 26] 7A 81 ll wraps SEQUENCE 30 81 ll (both one-octet long form); both lengths shrink together.
        Assert.AreEqual(0x7A, rewritten[0]);
        Assert.AreEqual(0x81, rewritten[1]);
        Assert.AreEqual(0x30, rewritten[3]);
        Assert.AreEqual(0x81, rewritten[4]);
        rewritten[2] = (byte)(rewritten[2] - shrink);
        rewritten[5] = (byte)(rewritten[5] - shrink);

        using KerberosEncryptedKdcReplyPart part = KerberosEncryptedKdcReplyPart.Decode(rewritten);

        Assert.AreEqual(KerberosTicketFlags.Forwardable | KerberosTicketFlags.OkAsDelegate, part.Flags);
    }

    private static byte[] EncodedPartWith(KerberosTicketFlags flags)
    {
        using KerberosEncryptedKdcReplyPart part = new()
        {
            ReplyType = KerberosMessageType.TgsReply,
            Key = new KerberosKey(18, new byte[32]),
            LastRequests = [],
            Nonce = 1,
            Flags = flags,
            AuthenticationTime = new DateTimeOffset(2026, 9, 28, 12, 0, 0, TimeSpan.Zero),
            EndTime = new DateTimeOffset(2026, 9, 28, 22, 0, 0, TimeSpan.Zero),
            ServerRealm = "EXAMPLE.TEST",
            ServerName = new KerberosPrincipalName(3, ["HTTP", "server.example.test"]),
        };
        return part.Encode();
    }
}
