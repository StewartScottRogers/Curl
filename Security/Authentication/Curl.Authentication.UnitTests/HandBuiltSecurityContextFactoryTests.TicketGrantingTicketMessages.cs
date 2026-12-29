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

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task FirstStep_PolicyWithACacheGivingNoTicket_AuthenticatesOnTheSystemRoute(bool expired)
    {
        ScriptedSecurityContextFactory system = new(new ScriptedSecurityContext(new SecurityContextStep(SecurityContextStatus.ContinueNeeded, [7])));

        SecurityContextStep step = await PolicyFirstStepAsync(system, expired);

        CollectionAssert.AreEqual(new byte[] { 7 }, step.Token);
    }

    [TestMethod]
    [DataRow(true, "Ticket expired")]
    [DataRow(false, "Matching credential not found (filename: ")]
    public async Task FirstStep_PolicyWithACacheGivingNoTicketAndTheSystemRouteFailing_KeepsTheCachesWords(bool expired, string words)
    {
        ScriptedSecurityContextFactory system = new(new ScriptedSecurityContext(new SecurityContextStep(SecurityContextStatus.Refused, [])));

        SecurityContextStep step = await PolicyFirstStepAsync(system, expired);

        Assert.AreEqual(SecurityContextStatus.Refused, step.Status);
        StringAssert.StartsWith(step.MechanismMessage, words);
    }

    /// <summary>The first step of a <c>--delegation policy</c> request whose cache holds an expired ticket-granting ticket, or another service's ticket only.</summary>
    private static async Task<SecurityContextStep> PolicyFirstStepAsync(ScriptedSecurityContextFactory system, bool expired)
    {
        CachedCredential cached = expired
            ? Cached(KerberosKdcClient.TicketGrantingServer(FakeKdc.Realm), new KerberosKey(18, new byte[32]), endTime: FakeKdc.Now.AddHours(-1))
            : Cached(new KerberosPrincipal(1, FakeKdc.Realm, ["host", "elsewhere"]), new KerberosKey(18, new byte[32]));
        HandBuiltSecurityContextFactory handBuilt = Factory(Tickets(new FakeKdc(), () => Cache(cached)));
        SecurityContextRequest request = Request(SecurityMechanism.Negotiate) with { Delegation = SecurityDelegation.Policy };
        using ISecurityContext context = new RoutingSecurityContextFactory(isWindows: false, system, handBuilt).Create(request);
        return await context.NextTokenAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None);
    }
}
