using Curl.Kerberos;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

// STD-552: MIT 1.22.3's words for a credential cache curl 8.24.0 cannot use, measured on Linux.
public sealed partial class HandBuiltSecurityContextFactoryTests
{
    [TestMethod]
    [DataRow("7f7f", "Unsupported credentials cache format version number", DisplayName = "not a cache")]
    [DataRow("", "Bad format in credentials cache", DisplayName = "empty")]
    [DataRow("05040000", "End of credential cache reached", DisplayName = "header only")]
    public async Task FirstStep_UnusableCacheFile_NamesTheFaultAndTheFile(string hex, string fault)
    {
        InMemoryKerberosFiles files = new InMemoryKerberosFiles().Add(DefaultCachePath, Convert.FromHexString(hex));

        SecurityContextStep step = await FirstStepAsync(Tickets(new FakeKdc(), () => Store(files)));

        TestDiagnostics.For(TestContext).Act("message", step.MechanismMessage);
        Assert.AreEqual(SecurityContextStatus.NoCredentials, step.Status);
        Assert.AreEqual($"No Kerberos credentials available: {fault} (filename: {DefaultCachePath})", step.MechanismMessage);
    }

    [TestMethod]
    [DataRow("MEMORY:", "No Kerberos credentials available (default cache: MEMORY:)")]
    [DataRow("BOGUS:x", "No Kerberos credentials available (default cache: BOGUS:x)")]
    [DataRow("KCM:", "No Kerberos credentials available: No KCM server found")]
    public async Task FirstStep_CacheOfAnUnusableType_SaysWhy(string cacheName, string message)
    {
        CredentialCacheStore store = new(new InMemoryKerberosFiles(), name => name == CredentialCacheStore.CacheNameVariable ? cacheName : null, () => 1000);

        SecurityContextStep step = await FirstStepAsync(Tickets(new FakeKdc(), () => store));

        TestDiagnostics.For(TestContext).Act("message", step.MechanismMessage);
        Assert.AreEqual(message, step.MechanismMessage);
    }

    [TestMethod]
    public async Task FirstStep_CacheTheUserMayNotRead_SaysItsPermissionsAreIncorrect()
    {
        KerberosServiceTicketSource tickets = Tickets(new FakeKdc(), () => throw new KerberosFileException(KerberosFileError.AccessDenied, "/root"));

        SecurityContextStep step = await FirstStepAsync(tickets);

        Assert.AreEqual(SecurityContextStatus.NoCredentials, step.Status);
        Assert.AreEqual("No Kerberos credentials available: Credentials cache permissions incorrect (filename: /root)", step.MechanismMessage);
    }

    [TestMethod]
    public async Task FirstStep_CacheFailureThatNamesNoFile_GivesNoMessage()
    {
        KerberosServiceTicketSource tickets = Tickets(new FakeKdc(), () => throw new KerberosFileException(KerberosFileError.KcmFailed, 1));

        SecurityContextStep step = await FirstStepAsync(tickets);

        TestDiagnostics.For(TestContext).Act("message", step.MechanismMessage);
        Assert.AreEqual(SecurityContextStatus.NoCredentials, step.Status);
        Assert.IsNull(step.MechanismMessage);
    }
}
