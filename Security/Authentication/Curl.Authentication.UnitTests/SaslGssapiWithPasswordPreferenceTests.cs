using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Authentication;

/// <summary>
/// Pins curl 8.24.0's <c>sasl_choose_krb5</c> (upstream tests 5033 to 5037, BL-6779): outside the Windows (SSPI) build, a user
/// with a password gets GSSAPI only when GSSAPI is the one mechanism preferred, whichever of SMTP, IMAP or POP3 asks.
/// </summary>
[TestClass]
public sealed class SaslGssapiWithPasswordPreferenceTests
{
    private static readonly string[] OfferedGssapiAndPlain = ["GSSAPI", "PLAIN"];

    private static readonly string[] OfferedGssapiOnly = ["GSSAPI"];

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(false, null, "user@curl.test", "secret", "PLAIN", DisplayName = "GSS-API build, no preference: PLAIN")]
    [DataRow(false, "*", "user@curl.test", "secret", "PLAIN", DisplayName = "GSS-API build, AUTH=*: PLAIN")]
    [DataRow(false, "GSSAPI", "user@curl.test", "secret", "GSSAPI", DisplayName = "GSS-API build, AUTH=GSSAPI: GSSAPI")]
    [DataRow(false, "gssapi", "user@curl.test", "secret", "GSSAPI", DisplayName = "GSS-API build, AUTH=gssapi: GSSAPI")]
    [DataRow(false, null, "EXAMPLE\\u", "p", "PLAIN", DisplayName = "GSS-API build, domain-qualified user: PLAIN")]
    [DataRow(false, null, "user@curl.test", "", "GSSAPI", DisplayName = "GSS-API build, empty password: GSSAPI")]
    [DataRow(true, null, "user@curl.test", "secret", "GSSAPI", DisplayName = "SSPI build, no preference: GSSAPI")]
    [DataRow(true, "*", "user@curl.test", "secret", "GSSAPI", DisplayName = "SSPI build, AUTH=*: GSSAPI")]
    public void ChooseMechanism_GssapiAndPlainOffered_UsesGssapiWithAPasswordOnlyWhenPreferred(bool sspiBuild, string? requiredMechanism, string user, string password, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("SSPI build / required mechanism / user", $"{sspiBuild} / {requiredMechanism ?? "none"} / {user}");
        SaslRequest request = new(new NetworkCredential(user, password), null, null, requiredMechanism, "smtp", "mail.curl.test");

        string? chosen = Authenticator(sspiBuild).ChooseMechanism(request, OfferedGssapiAndPlain);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("chosen mechanism", expected, chosen);
        Assert.AreEqual(expected, chosen);
    }

    [TestMethod]
    public void ChooseMechanism_OnlyGssapiOfferedWithAPasswordAndNoPreference_ChoosesNothingOffWindows()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        SaslRequest request = new(new NetworkCredential("user@curl.test", "secret"), null, null, null, "imap", "mail.curl.test");

        string? chosen = Authenticator(sspiBuild: false).ChooseMechanism(request, OfferedGssapiOnly);

        diagnostics.Act("chosen mechanism", chosen ?? "none");
        diagnostics.Assert("chosen mechanism", "none", chosen ?? "none");
        Assert.IsNull(chosen);
    }

    [TestMethod]
    [DataRow("GSSAPI,PLAIN", "secret", false, "PLAIN", DisplayName = "GSSAPI and PLAIN with a password off Windows: PLAIN")]
    [DataRow("GSSAPI,PLAIN", "secret", true, "GSSAPI", DisplayName = "GSSAPI and PLAIN with a password on Windows: GSSAPI")]
    [DataRow("GSSAPI,PLAIN", "", false, "GSSAPI", DisplayName = "GSSAPI and PLAIN with no password: GSSAPI")]
    [DataRow("LOGIN,PLAIN", "secret", true, "PLAIN", DisplayName = "LOGIN and PLAIN: GSSAPI is not allowed")]
    [DataRow("LOGIN", "secret", true, "LOGIN", DisplayName = "one named mechanism")]
    [DataRow("EXTERNAL,PLAIN", "", false, "EXTERNAL", DisplayName = "EXTERNAL named with PLAIN and no password: EXTERNAL")]
    [DataRow("EXTERNAL,PLAIN", "secret", false, "PLAIN", DisplayName = "EXTERNAL named with PLAIN and a password: PLAIN")]
    public void ChooseMechanism_SeveralMechanismsAllowed_ChoosesOnlyAmongThem(string allowed, string password, bool sspiBuild, string expected)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("allowed / password / SSPI build", $"{allowed} / {password} / {sspiBuild}");
        string[] names = allowed.Split(',');
        SaslRequest request = new(
            new NetworkCredential("user@curl.test", password), null, null, names.Length == 1 ? names[0] : "*", "pop", "mail.curl.test", 110, names.Length == 1 ? null : names.ToHashSet(StringComparer.OrdinalIgnoreCase));

        string? chosen = Authenticator(sspiBuild).ChooseMechanism(request, ["EXTERNAL", "GSSAPI", "PLAIN", "LOGIN"]);

        diagnostics.Act("chosen mechanism", chosen);
        diagnostics.Assert("chosen mechanism", expected, chosen);
        Assert.AreEqual(expected, chosen);
    }

    private static SaslAuthenticator Authenticator(bool sspiBuild) =>
        new(Encoding.UTF8, new ScriptedSecurityContextFactory()) { WordsGssapiFailuresAsSspi = sspiBuild };
}
