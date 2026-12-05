using System.Buffers.Binary;

namespace Curl.Kerberos;

/// <summary>
/// Pins the AP-REQ's <c>ap-options</c> on the wire (BL-6219, fitness finding STD-259): curl's
/// <c>Curl_gss_init_sec_context</c> with <c>mutual_auth</c> (HTTP Negotiate, SOCKS5 GSS-API)
/// asks <c>GSS_C_MUTUAL_FLAG</c>, which MIT sends as <c>mutual-required</c>, the DER bit string
/// <c>03 05 00 20 00 00 00</c> (0x20000000), and the checksum's flag 0x02; without it (SASL
/// <c>GSSAPI</c>) the options are zero and the acceptor sends no AP-REP.
/// </summary>
[TestClass]
public sealed class KerberosGssContextMutualAuthenticationTests
{
    // AP-REQ's pvno [0] 5 and msg-type [1] 14, then ap-options [2], a 32-bit BIT STRING with no unused bits.
    private static readonly byte[] ApRequestHeaderThenApOptionsTag = Hex.Bytes("A003020105 A10302010E A207 0305 00");

    [TestMethod]
    public void NextToken_MutualAuthenticationAsked_SendsMutualRequiredApOptionsAndTheMutualChecksumFlag()
    {
        FakeGssAcceptor acceptor = new(KerberosEncryptionType.Aes256CtsHmacSha196);
        using KerberosGssContext context = KerberosGssContextTests.NewContext(
            acceptor,
            new KerberosGssContextOptions { RequestedFlags = KerberosGssFlags.MutualAuthentication | KerberosGssFlags.ReplayDetection });

        byte[] token = context.NextToken([]);

        Assert.AreEqual(0x20000000u, ApOptionsOnTheWire(token));
        acceptor.Accept(token);
        Assert.AreEqual(KerberosApOptions.MutualRequired, acceptor.Request!.Options);
        uint checksumFlags = BinaryPrimitives.ReadUInt32LittleEndian(acceptor.Authenticator!.Checksum!.Value.AsSpan(20));
        Assert.AreEqual((uint)KerberosGssFlags.MutualAuthentication, checksumFlags & (uint)KerberosGssFlags.MutualAuthentication);
        Assert.IsFalse(context.IsCompleted, "the context waits for the acceptor's AP-REP");
    }

    [TestMethod]
    public void NextToken_MutualAuthenticationAsked_FailsWhenTheAcceptorAnswersWithoutProvingItself()
    {
        FakeGssAcceptor acceptor = new(KerberosEncryptionType.Aes256CtsHmacSha196);
        using KerberosGssContext context = KerberosGssContextTests.NewContext(acceptor);
        acceptor.Accept(context.NextToken([]));
        byte[] otherKey = Enumerable.Repeat((byte)0x33, acceptor.SessionKey.Length).ToArray();

        KerberosGssException failure = Assert.ThrowsExactly<KerberosGssException>(() => context.NextToken(acceptor.Reply(otherKey)));

        Assert.AreEqual(KerberosGssError.MutualAuthenticationFailed, failure.Error);
        Assert.IsFalse(context.IsCompleted);
    }

    [TestMethod]
    public void NextToken_MutualAuthenticationNotAsked_SendsZeroApOptionsAndCompletesAtOnce()
    {
        FakeGssAcceptor acceptor = new(KerberosEncryptionType.Aes256CtsHmacSha196);
        using KerberosGssContext context = KerberosGssContextTests.NewContext(acceptor, new KerberosGssContextOptions { RequestedFlags = KerberosGssFlags.ReplayDetection });

        byte[] token = context.NextToken([]);

        Assert.AreEqual(0u, ApOptionsOnTheWire(token));
        acceptor.Accept(token);
        uint checksumFlags = BinaryPrimitives.ReadUInt32LittleEndian(acceptor.Authenticator!.Checksum!.Value.AsSpan(20));
        Assert.AreEqual(0u, checksumFlags & (uint)KerberosGssFlags.MutualAuthentication);
        Assert.IsTrue(context.IsCompleted);
    }

    /// <summary>Reads the four bytes of <c>ap-options</c> straight from the token's DER, as the review decoded them.</summary>
    private static uint ApOptionsOnTheWire(byte[] token)
    {
        int at = token.AsSpan().IndexOf(ApRequestHeaderThenApOptionsTag);
        Assert.IsTrue(at >= 0, "the AP-REQ's header and ap-options tag");
        return BinaryPrimitives.ReadUInt32BigEndian(token.AsSpan(at + ApRequestHeaderThenApOptionsTag.Length));
    }
}
