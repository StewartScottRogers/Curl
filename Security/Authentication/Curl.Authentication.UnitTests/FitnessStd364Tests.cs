using System.Buffers.Binary;
using Curl.Kerberos;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins fitness finding STD-364 (BL-6550, ADR-1578): off Windows, <c>--delegation policy</c> with
/// <c>KRB5CCNAME=KEYRING:session:r2k</c> delegates when the service ticket is ok-as-delegate, as
/// MIT GSS-API curl does, because the hand-built route now reads the kernel keyring's cache rather
/// than answering no credentials and handing the exchange to the undelegated system route; without
/// ok-as-delegate it still sends no delegation. The keyring is an in-memory one laid out as MIT's
/// <c>cc_keyring.c</c> lays it out after <c>krb5_cc_initialize</c> and <c>krb5_cc_copy_creds</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd364Tests
{
    private const string Host = "server.example.test";

    private const uint DelegationFlag = 0x01;

    private const string KeyringCacheName = "KEYRING:session:r2k";

    private static readonly byte[] RandomBytes = [.. Enumerable.Range(1, 64).Select(value => (byte)value)];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task PolicyDelegation_KeyringCacheWithOkAsDelegateServiceTicket_DelegatesOnTheHandBuiltRoute()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        FakeKdc kdc = new();
        diagnostics.Arrange("KRB5CCNAME", KeyringCacheName);
        diagnostics.Arrange("service ticket flags", KerberosTicketFlags.OkAsDelegate);

        FakeGssAcceptor acceptor = await FirstTokenAsync(kdc, KerberosTicketFlags.OkAsDelegate);

        uint flags = ChecksumFlags(acceptor);
        diagnostics.Act("checksum flags", flags);
        diagnostics.Act("checksum length", acceptor.Authenticator!.Checksum!.Value.Length);
        diagnostics.Assert("delegation flag", DelegationFlag, flags & DelegationFlag);
        Assert.AreEqual(DelegationFlag, flags & DelegationFlag);
        Assert.IsGreaterThan(24, acceptor.Authenticator!.Checksum!.Value.Length, "The checksum carries the KRB-CRED.");
        Assert.AreEqual(KerberosKdcOptions.Forwarded | KerberosKdcOptions.Forwardable, kdc.Requests.Single().Body.Options);
    }

    [TestMethod]
    public async Task PolicyDelegation_KeyringCacheWithoutOkAsDelegate_SendsNoDelegation()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        FakeKdc kdc = new();
        diagnostics.Arrange("KRB5CCNAME", KeyringCacheName);
        diagnostics.Arrange("service ticket flags", KerberosTicketFlags.None);

        FakeGssAcceptor acceptor = await FirstTokenAsync(kdc, KerberosTicketFlags.None);

        uint flags = ChecksumFlags(acceptor);
        diagnostics.Act("checksum flags", flags);
        diagnostics.Assert("delegation flag", 0u, flags & DelegationFlag);
        Assert.AreEqual(0u, flags & DelegationFlag);
        Assert.HasCount(24, acceptor.Authenticator!.Checksum!.Value, "No DlgOpt, Dlgth or KRB-CRED.");
        Assert.IsEmpty(kdc.Requests);
    }

    /// <summary>Makes the first token of a Kerberos <c>policy</c> request through the off-Windows router and has the acceptor read it.</summary>
    private static async Task<FakeGssAcceptor> FirstTokenAsync(FakeKdc kdc, KerberosTicketFlags serviceTicketFlags)
    {
        FakeKeyring keyring = new();
        int collection = keyring.AddKeyring(IKerberosKeyring.SessionKeyring, "_krb_r2k");
        int cache = keyring.AddKeyring(collection, "r2k");
        keyring.AddUserKey(cache, "__krb5_princ__", [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 12, .. "EXAMPLE.TEST"u8, 0, 0, 0, 5, .. "alice"u8]);
        keyring.AddUserKey(cache, "krbtgt", CredentialCacheWriter.WriteCredential(Cached(KerberosKdcClient.TicketGrantingServer(FakeKdc.Realm), FakeKdc.TicketGrantingSessionKey, KerberosTicketFlags.Forwardable)));
        KerberosPrincipal service = new(KerberosServiceTicketSource.HostBasedServiceNameType, FakeKdc.Realm, ["HTTP", Host]);
        keyring.AddUserKey(cache, "HTTP", CredentialCacheWriter.WriteCredential(Cached(service, FakeKdc.ServiceSessionKey, serviceTicketFlags)));

        KerberosConfiguration configuration = new KerberosConfigurationStore(
            new InMemoryKerberosFiles().Add("/etc/krb5.conf", "[realms]\n EXAMPLE.TEST = {\n kdc = kdc.example.test\n }\n"),
            _ => null).Read();
        KerberosServiceTicketSource tickets = new(
            () => configuration,
            () => new CredentialCacheStore(new InMemoryKerberosFiles(), name => name == CredentialCacheStore.CacheNameVariable ? KeyringCacheName : null, () => 1000, keyring: keyring),
            _ => new KerberosKdcClient(configuration, new FakeSrvLookup(), kdc, new FixedTimeProvider(FakeKdc.Now), new FixedKerberosRandomSource(RandomBytes)));
        HandBuiltSecurityContextFactory handBuilt = new(tickets, new FixedTimeProvider(FakeKdc.Now), new FixedKerberosRandomSource(RandomBytes), new FixedNtlmRandomSource(RandomBytes));
        RoutingSecurityContextFactory router = new(isWindows: false, new UnusedSystemFactory(), handBuilt);

        using ISecurityContext context = router.Create(new SecurityContextRequest(SecurityMechanism.Kerberos, "HTTP", Host) { MutualAuthentication = true, Delegation = SecurityDelegation.Policy });
        SecurityContextStep first = await context.NextTokenAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None);
        Assert.AreEqual(SecurityContextStatus.ContinueNeeded, first.Status, "The hand-built route answers; the system route is never asked.");
        FakeGssAcceptor acceptor = new(KerberosEncryptionType.Aes256CtsHmacSha196);
        acceptor.Accept(first.Token);
        return acceptor;
    }

    private static uint ChecksumFlags(FakeGssAcceptor acceptor) => BinaryPrimitives.ReadUInt32LittleEndian(acceptor.Authenticator!.Checksum!.Value.AsSpan(20));

    private static CachedCredential Cached(KerberosPrincipal server, byte[] sessionKey, KerberosTicketFlags flags) => new()
    {
        Client = FakeKdc.Alice,
        Server = server,
        SessionKey = new KerberosKey(18, [.. sessionKey]),
        AuthenticationTime = FakeKdc.Now.AddHours(-1),
        StartTime = DateTimeOffset.UnixEpoch,
        EndTime = FakeKdc.Now.AddHours(1),
        RenewUntil = DateTimeOffset.UnixEpoch,
        IsEncryptedInSessionKey = false,
        Flags = flags,
        Addresses = [],
        AuthorizationData = [],
        Ticket = FakeKdc.TicketFor(new KerberosPrincipalName(server.NameType, server.Components)).Encode(),
        SecondTicket = [],
    };

    /// <summary>The system GSS-API route, which a cache the hand-built route reads must never reach.</summary>
    private sealed class UnusedSystemFactory : ISecurityContextFactory
    {
        public ISecurityContext Create(SecurityContextRequest request) => throw new AssertFailedException("The system GSS-API route was asked.");
    }
}
