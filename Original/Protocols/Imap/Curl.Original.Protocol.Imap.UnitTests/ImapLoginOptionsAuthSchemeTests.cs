using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>Pins what the auth schemes leave IMAP to log in with (curl 8.24.0, BL-7465).</summary>
[TestClass]
public sealed class ImapLoginOptionsAuthSchemeTests
{
    [TestMethod]
    [DataRow(null, HttpAuthSchemes.Basic, true, true)]
    [DataRow(null, HttpAuthSchemes.Digest, false, false)]
    [DataRow(null, HttpAuthSchemes.None, false, true)]
    [DataRow("AUTH=*", HttpAuthSchemes.Digest, true, true)]
    [DataRow("AUTH=PLAIN", HttpAuthSchemes.Digest, false, true)]
    public void Parse_UnderAuthSchemes_AllowsLoginAndPlainOnlyWhereCurlDoes(string? options, HttpAuthSchemes schemes, bool login, bool plain)
    {
        ImapLoginOptions parsed = ImapLoginOptions.Parse(options, schemes)!;

        Assert.AreEqual(login, parsed.AllowsLogin);
        Assert.AreEqual(plain, parsed.Prefers("PLAIN"));
    }
}
