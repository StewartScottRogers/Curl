using Curl.Protocol.Abstractions;

namespace Curl.Protocol.Abstractions;

/// <summary>Pins the mechanisms the auth schemes prefer (curl 8.24.0, BL-7465).</summary>
[TestClass]
public sealed class SaslMechanismPreferenceAuthSchemeTests
{
    [TestMethod]
    [DataRow(HttpAuthSchemes.Basic, null, true)]
    [DataRow(HttpAuthSchemes.Digest, "DIGEST-MD5", false)]
    [DataRow(HttpAuthSchemes.Ntlm, "NTLM", false)]
    [DataRow(HttpAuthSchemes.Negotiate, "GSSAPI", false)]
    [DataRow(HttpAuthSchemes.Basic | HttpAuthSchemes.Negotiate, "*", false)]
    [DataRow(HttpAuthSchemes.Bearer, "*", false)]
    [DataRow(HttpAuthSchemes.None, null, false)]
    public void Constructor_AuthSchemes_PreferTheirMechanismsAndLimitLoginsWithoutSasl(HttpAuthSchemes schemes, string? required, bool allowsLogin)
    {
        var preference = new SaslMechanismPreference(schemes);

        Assert.AreEqual(required, preference.RequiredMechanism);
        Assert.AreEqual(allowsLogin, preference.AllowsLoginWithoutSasl);
    }

    [TestMethod]
    public void SchemesOf_ATransfer_GivesItsAuthSchemesOrBasicWithoutHttpOptions()
    {
        var url = CurlUrl.Parse("pop3://x/1");
        var plain = new TransferContext { Url = url, Output = Stream.Null };
        var digest = new TransferContext { Url = url, Output = Stream.Null, Http = new HttpRequestOptions { AuthSchemes = HttpAuthSchemes.Digest } };

        Assert.AreEqual(HttpAuthSchemes.Basic, SaslMechanismPreference.SchemesOf(plain));
        Assert.AreEqual(HttpAuthSchemes.Digest, SaslMechanismPreference.SchemesOf(digest));
    }

    [TestMethod]
    public void TryAdd_AMechanismAfterSchemes_ReplacesThem()
    {
        var preference = new SaslMechanismPreference(HttpAuthSchemes.Digest);

        Assert.IsTrue(preference.TryAdd("PLAIN"));

        Assert.AreEqual("PLAIN", preference.RequiredMechanism);
    }
}
