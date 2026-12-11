using Curl.Kerberos;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

// STD-452: the hand-built Negotiate route gives MIT's minor message for the failures curl 8.23.0's -v names them by
// (measured against an MIT KDC and Apache mod_auth_gssapi), and its SPNEGO offer leaves NTLMSSP out, as curl 8.23.0's
// gss_set_neg_mechs does.
public sealed partial class HandBuiltSecurityContextFactoryTests
{
    [TestMethod]
    public async Task FirstStep_NoCredentialCacheFile_NamesTheDefaultCacheInItsMessage()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("KRB5CCNAME", "FILE:/tmp/none, which does not exist");
        CredentialCacheStore store = new(new InMemoryKerberosFiles(), name => name == CredentialCacheStore.CacheNameVariable ? "FILE:/tmp/none" : null, () => 1000);

        SecurityContextStep step = await FirstStepAsync(new KerberosServiceTicketSource(() => KerberosConfiguration.Empty, () => store, _ => throw new AssertFailedException("No KDC client is needed.")));

        diagnostics.Act("message", step.MechanismMessage);
        Assert.AreEqual(SecurityContextStatus.NoCredentials, step.Status);
        Assert.AreEqual("No Kerberos credentials available (default cache: FILE:/tmp/none)", step.MechanismMessage);
    }

    [TestMethod]
    public async Task FirstStep_CacheFileTooShort_GivesNoMessage()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("credential cache", "one byte, so truncated");
        InMemoryKerberosFiles files = new InMemoryKerberosFiles().Add(DefaultCachePath, [0x05]);

        SecurityContextStep step = await FirstStepAsync(Tickets(new FakeKdc(), () => Store(files)));

        diagnostics.Act("message", step.MechanismMessage);
        Assert.AreEqual(SecurityContextStatus.NoCredentials, step.Status);
        Assert.IsNull(step.MechanismMessage);
    }

    [TestMethod]
    public async Task FirstStep_CacheMissingAndItsNameCannotBeMade_GivesNoMessage()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("credential cache", "not found, then its name holds an unknown token");
        int calls = 0;
        CredentialCacheStore CreateStore() => ++calls == 1
            ? throw new KerberosFileException(KerberosFileError.NotFound)
            : throw new KerberosFileException(KerberosFileError.PathTokenInvalid);

        SecurityContextStep step = await FirstStepAsync(new KerberosServiceTicketSource(() => KerberosConfiguration.Empty, CreateStore, _ => throw new AssertFailedException("No KDC client is needed.")));

        diagnostics.Act("message", step.MechanismMessage);
        Assert.AreEqual(2, calls);
        Assert.AreEqual(SecurityContextStatus.NoCredentials, step.Status);
        Assert.IsNull(step.MechanismMessage);
    }

    [TestMethod]
    public async Task FirstStep_KdcDoesNotKnowTheService_NamesThePrincipalInItsMessage()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        KerberosPrincipalName server = new(KerberosServiceTicketSource.HostBasedServiceNameType, ["HTTP", Host]);
        FakeKdc kdc = new() { Override = _ => ServerUnknownError(server) };
        diagnostics.Arrange("KDC error code", "7, KDC_ERR_S_PRINCIPAL_UNKNOWN");

        SecurityContextStep step = await FirstStepAsync(Tickets(kdc, () => Cache(TicketGrantingTicket())));

        diagnostics.Act("message", step.MechanismMessage);
        Assert.AreEqual(SecurityContextStatus.Refused, step.Status);
        Assert.AreEqual($"Server HTTP/{Host}@{FakeKdc.Realm} not found in Kerberos database", step.MechanismMessage);
    }

    [TestMethod]
    public async Task FirstStep_OtherKdcRefusal_GivesNoMessage()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        FakeKdc kdc = new() { Override = _ => FakeKdc.Error(32) };
        diagnostics.Arrange("KDC error code", 32);

        SecurityContextStep step = await FirstStepAsync(Tickets(kdc, () => Cache(TicketGrantingTicket())));

        diagnostics.Act("message", step.MechanismMessage);
        Assert.IsNull(step.MechanismMessage);
    }

    [TestMethod]
    public async Task Negotiate_FirstToken_OffersNoNtlmssp()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        SecurityContextStep step = await FirstStepAsync(Tickets(new FakeKdc(), () => Cache(TicketGrantingTicket())));

        string[] mechanisms = ReadNegTokenInit(step.Token).Mechanisms;

        diagnostics.Act("offered mechanisms", string.Join(" ", mechanisms));
        CollectionAssert.DoesNotContain(mechanisms, SpnegoMechanism.Ntlmssp);
        CollectionAssert.DoesNotContain(SpnegoMechanism.MitKerberosMechanismTypes.ToArray(), "1.3.6.1.4.1.311.2.2.10");
    }

    private static async Task<SecurityContextStep> FirstStepAsync(KerberosServiceTicketSource tickets)
    {
        using ISecurityContext context = Factory(tickets).Create(Request(SecurityMechanism.Negotiate));
        return await context.NextTokenAsync(ReadOnlyMemory<byte>.Empty, CancellationToken.None);
    }

    // An MIT KDC's KRB-ERROR for a TGS request names the server asked for and its realm.
    private static byte[] ServerUnknownError(KerberosPrincipalName server) => new KerberosErrorMessage
    {
        ServerTime = FakeKdc.Now,
        ServerMicroseconds = 0,
        ErrorCode = 7,
        Realm = FakeKdc.Realm,
        ServerName = server,
    }.Encode();
}
