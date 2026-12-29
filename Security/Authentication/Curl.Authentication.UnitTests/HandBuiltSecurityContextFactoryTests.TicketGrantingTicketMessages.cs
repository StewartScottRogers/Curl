using Curl.Kerberos;
using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

// BL-7525: MIT 1.22.3's words for a cache that reads but gives no ticket-granting ticket, measured with curl 8.24.0.
public sealed partial class HandBuiltSecurityContextFactoryTests
{
    private const string NoCredentialsMajor = "No credentials were supplied, or the credentials were unavailable or inaccessible. ";

    [TestMethod]
    public async Task FirstStep_CacheWithNoCredential_SaysTheCacheIsEmpty()
    {
        SecurityContextStep step = await FirstStepAsync(Tickets(new FakeKdc(), () => Cache()));

        Assert.AreEqual(NoCredentialsMajor + "Credential cache is empty", step.MechanismMessage);
        Assert.AreEqual(
            "gss_init_sec_context() failed: " + NoCredentialsMajor + "Credential cache is empty. ",
            NegotiateFailureLines.For(step.Status, wordsAsSspi: false, step.MechanismMessage));
    }

    [TestMethod]
    public async Task FirstStep_CacheWithOtherTicketsOnly_SaysNoCredentialMatches()
    {
        CachedCredential other = Cached(new KerberosPrincipal(1, FakeKdc.Realm, ["host", "elsewhere"]), new KerberosKey(18, new byte[32]));

        SecurityContextStep step = await FirstStepAsync(Tickets(new FakeKdc(), () => Cache(other)));

        Assert.AreEqual(SecurityContextStatus.Refused, step.Status);
        Assert.AreEqual($"Matching credential not found (filename: {DefaultCachePath})", step.MechanismMessage);
    }

    [TestMethod]
    public async Task FirstStep_CacheWhoseTicketGrantingTicketIsOld_SaysTheTicketExpired()
    {
        CachedCredential expired = Cached(KerberosKdcClient.TicketGrantingServer(FakeKdc.Realm), new KerberosKey(18, new byte[32]), endTime: FakeKdc.Now.AddHours(-1));

        SecurityContextStep step = await FirstStepAsync(Tickets(new FakeKdc(), () => Cache(expired)));

        Assert.AreEqual("Ticket expired", step.MechanismMessage);
    }
}
