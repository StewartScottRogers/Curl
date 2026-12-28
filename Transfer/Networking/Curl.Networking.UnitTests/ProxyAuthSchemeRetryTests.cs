using Curl.Protocol.Abstractions;

namespace Curl.Networking;

[TestClass]
public sealed class ProxyAuthSchemeRetryTests
{
    [TestMethod]
    [DataRow(null, HttpAuthSchemes.None)]
    [DataRow("Basic dTpw", HttpAuthSchemes.Basic)]
    [DataRow("basic dTpw", HttpAuthSchemes.Basic)]
    [DataRow("Digest username=\"u\"", HttpAuthSchemes.Digest)]
    [DataRow("NTLM TlRMTVNTUAAB", HttpAuthSchemes.None)]
    [DataRow("", HttpAuthSchemes.None)]
    public void SchemeSent_NamesTheBasicOrDigestSchemeOfTheValue(string? authorization, HttpAuthSchemes expected)
    {
        var actual = ProxyAuthSchemeRetry.SchemeSent(authorization);

        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void AllowedOffered_ReturnsTheOfferedSchemesThatAreAllowed()
    {
        string[] challenges = ["Digest realm=\"r\", nonce=\"a\"", "Basic realm=\"r\""];

        var actual = ProxyAuthSchemeRetry.AllowedOffered(challenges, HttpAuthSchemes.Basic);

        Assert.AreEqual(HttpAuthSchemes.Basic, actual);
    }

    [TestMethod]
    public void AllowedOffered_ReadsSchemesAfterACommaAndABareSchemeName()
    {
        string[] challenges = ["Negotiate, \tBasic", "digest"];

        var actual = ProxyAuthSchemeRetry.AllowedOffered(challenges, HttpAuthSchemes.Any);

        Assert.AreEqual(HttpAuthSchemes.Basic | HttpAuthSchemes.Digest, actual);
    }

    [TestMethod]
    public void AllowedOffered_IgnoresASchemeNotAllowedOrOnlyAPrefixOfAnotherName()
    {
        string[] challenges = ["Basicity realm=\"r\"", "Digest realm=\"r\"", "NTLM"];

        var actual = ProxyAuthSchemeRetry.AllowedOffered(challenges, HttpAuthSchemes.Basic | HttpAuthSchemes.Ntlm);

        Assert.AreEqual(HttpAuthSchemes.None, actual);
    }
}
