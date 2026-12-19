using Curl.Original.Protocol.Ldap;
using Curl.Ssh.Negotiation;

using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins the libraries <see cref="EngineComposition.CreateProtocolHandlers" /> gives the LDAP and SSH
/// handlers, as the platform's curl is built: WinLDAP on Windows and OpenLDAP elsewhere, and the
/// OpenSSL build's SSH algorithms on every platform (BL-1356, BL-6889).
/// </summary>
[TestClass]
public sealed class EngineCompositionPlatformLibraryTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(true, LdapDialect.WinLdap)]
    [DataRow(false, LdapDialect.OpenLdap)]
    public void LdapDialectFor_EachPlatform_IsItsCurlsLdapLibrary(bool runsOnWindows, LdapDialect expected)
    {
        Diagnostics.Arrange("runsOnWindows", runsOnWindows);
        LdapDialect dialect = EngineComposition.LdapDialectFor(runsOnWindows);
        Diagnostics.Act("LDAP dialect", dialect);

        Diagnostics.Assert("LDAP dialect", expected, dialect);
        Assert.AreEqual(expected, dialect);
    }

    [TestMethod]
    public void SshAlgorithmPreferencesFor_EveryPlatform_IsTheOpenSslBuilds()
    {
        SshAlgorithmPreferences preferences = EngineComposition.SshAlgorithmPreferencesFor();
        Diagnostics.Act("cryptography backend", preferences.CryptographyBackend);

        Diagnostics.Assert("is the OpenSSL reference", true, ReferenceEquals(SshAlgorithmPreferences.OpenSslReference, preferences));
        Assert.AreSame(SshAlgorithmPreferences.OpenSslReference, preferences);
        Assert.AreEqual("openssl compatible", preferences.CryptographyBackend);
    }

    [TestMethod]
    public void SshAlgorithmPreferencesFor_EveryPlatform_OffersEcdsaAndEd25519HostKeys()
    {
        IReadOnlyList<string> hostKeys = EngineComposition.SshAlgorithmPreferencesFor().ServerHostKey;
        Diagnostics.Act("host keys offered", string.Join(',', hostKeys));

        Diagnostics.Assert("first host key", "ecdsa-sha2-nistp256", hostKeys[0]);
        Assert.AreEqual("ecdsa-sha2-nistp256", hostKeys[0]);
        Assert.IsTrue(hostKeys.Contains("ssh-ed25519"));
    }
}
