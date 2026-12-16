using Curl.Testing;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins how <see cref="SaslMechanismPreference" /> accumulates <c>AUTH=</c> values as curl 8.24.0's
/// <c>Curl_sasl_parse_url_auth_option</c> does (BL-6793).
/// </summary>
[TestClass]
public sealed class SaslMechanismPreferenceTests
{
    private const string DefaultSet = "CRAM-MD5,DIGEST-MD5,GSSAPI,LOGIN,OAUTHBEARER,PLAIN,SCRAM-SHA-1,SCRAM-SHA-256,XOAUTH2";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("", null, DefaultSet, null, DisplayName = "no option: the default set, nothing required")]
    [DataRow("*", "*", DefaultSet, null, DisplayName = "AUTH=*")]
    [DataRow("PLAIN", "PLAIN", "PLAIN", null, DisplayName = "one mechanism clears the default")]
    [DataRow("plain", "PLAIN", "PLAIN", null, DisplayName = "in any case")]
    [DataRow("EXTERNAL", "EXTERNAL", "EXTERNAL", null, DisplayName = "EXTERNAL named")]
    [DataRow("GSSAPI|PLAIN", "*", "GSSAPI,PLAIN", "GSSAPI,PLAIN", DisplayName = "two mechanisms accumulate")]
    [DataRow("PLAIN|PLAIN", "PLAIN", "PLAIN", null, DisplayName = "a repeat adds nothing")]
    [DataRow("*|PLAIN", "*", DefaultSet, null, DisplayName = "AUTH=* then PLAIN: PLAIN is already in the default set")]
    [DataRow("PLAIN|*", "*", DefaultSet, null, DisplayName = "PLAIN then AUTH=*: the default set again")]
    [DataRow("*|EXTERNAL", "*", "CRAM-MD5,DIGEST-MD5,EXTERNAL,GSSAPI,LOGIN,OAUTHBEARER,PLAIN,SCRAM-SHA-1,SCRAM-SHA-256,XOAUTH2", "CRAM-MD5,DIGEST-MD5,EXTERNAL,GSSAPI,LOGIN,OAUTHBEARER,PLAIN,SCRAM-SHA-1,SCRAM-SHA-256,XOAUTH2", DisplayName = "AUTH=* then EXTERNAL adds it")]
    public void TryAdd_Values_AccumulateAsCurl(string values, string? expectedRequired, string expectedPreferred, string? expectedAllowed)
    {
        Diagnostics.Arrange("values", values);
        var preference = new SaslMechanismPreference();

        foreach (string value in values.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            Assert.IsTrue(preference.TryAdd(value));
        }

        string preferred = string.Join(",", preference.Preferred.Order(StringComparer.Ordinal));
        string? allowed = preference.AllowedMechanisms is null ? null : string.Join(",", preference.AllowedMechanisms.Order(StringComparer.Ordinal));
        Diagnostics.Act("required, preferred, allowed", $"{preference.RequiredMechanism} {preferred} {allowed}");
        Diagnostics.Assert("preferred", expectedPreferred, preferred);
        Assert.AreEqual(expectedPreferred, preferred);
        Assert.AreEqual(expectedRequired, preference.RequiredMechanism);
        Assert.AreEqual(expectedAllowed, allowed);
        Assert.AreEqual(values.Length > 0, preference.OptionsGiven);
    }

    [TestMethod]
    [DataRow(null, "")]
    [DataRow("", "")]
    [DataRow("AUTH=PLAIN", "AUTH=PLAIN")]
    [DataRow("AUTH=PLAIN;", "AUTH=PLAIN")]
    [DataRow("AUTH=PLAIN;AUTH=LOGIN", "AUTH=PLAIN|AUTH=LOGIN")]
    public void SplitLoginOptions_NoEmptyEntry_ListsTheOptions(string? options, string expected) =>
        Assert.AreEqual(expected, string.Join("|", SaslMechanismPreference.SplitLoginOptions(options)!));

    [TestMethod]
    [DataRow(";")]
    [DataRow(";AUTH=PLAIN")]
    [DataRow("AUTH=PLAIN;;AUTH=LOGIN")]
    [DataRow("AUTH=PLAIN;;")]
    public void SplitLoginOptions_EmptyEntryBesideOneTrailingSemicolon_IsNull(string options) =>
        Assert.IsNull(SaslMechanismPreference.SplitLoginOptions(options));

    [TestMethod]
    [DataRow("")]
    [DataRow("USER")]
    [DataRow("NTLM")]
    [DataRow("+APOP")]
    [DataRow("**")]
    public void TryAdd_ValueCurlRefuses_IsFalseAndChangesNothing(string value)
    {
        Diagnostics.Arrange("value", value);
        var preference = new SaslMechanismPreference();

        bool added = preference.TryAdd(value);

        Diagnostics.Assert("added", false, added);
        Assert.IsFalse(added);
        Assert.IsFalse(preference.OptionsGiven);
        Assert.AreEqual(DefaultSet, string.Join(",", preference.Preferred.Order(StringComparer.Ordinal)));
    }

    [TestMethod]
    public void PreferNone_ThenAMechanism_StartsFromAnEmptySet()
    {
        var preference = new SaslMechanismPreference();

        preference.PreferNone();
        Assert.AreEqual(0, preference.Preferred.Count);
        Assert.IsTrue(preference.TryAdd("PLAIN"));

        Assert.AreEqual("PLAIN", string.Join(",", preference.Preferred));
    }

    [TestMethod]
    [DataRow("plain", true)]
    [DataRow("SCRAM-SHA-256", true)]
    [DataRow("NTLM", false)]
    public void IsKnownMechanism_AnyCase_IsTrueForCurlsMechanisms(string mechanism, bool expected) =>
        Assert.AreEqual(expected, SaslMechanismPreference.IsKnownMechanism(mechanism));
}
