using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// STD-534 (BL-7007): curl 8.24.0 answers no Digest challenge for an empty user with an empty
/// password (<c>-u :</c>, <c>-U :</c>): one request, the 401 or 407 as the result, even for a
/// challenge its SSPI would refuse (measured 2026-12-22 with Record-CurlExchange.ps1).
/// </summary>
[TestClass]
public sealed class DigestEmptyCredentialTests
{
    [TestMethod]
    [DataRow(false, "Digest realm=\"r\", nonce=\"n\"", DisplayName = "curl's own")]
    [DataRow(true, "Digest realm=\"r\", nonce=\"n\"", DisplayName = "SSPI")]
    [DataRow(true, "Digest realm=\"r\", nonce=\"n\", algorithm=SHA-256", DisplayName = "SSPI, a challenge it refuses")]
    public void CreateAuthorization_EmptyUserAndPassword_AnswersNothing(bool matchesSspiBuild, string challenge)
    {
        DigestAuthenticator authenticator = new(Encoding.UTF8, () => "c", matchesSspiBuild: matchesSspiBuild);
        HttpAuthRequest request = new("GET", CurlUrl.Parse("http://127.0.0.1/"), "/", new NetworkCredential(string.Empty, string.Empty), null, HttpAuthSchemes.Digest, IsProxy: false);

        string? value = authenticator.CreateAuthorization(request, [challenge]);

        Assert.IsNull(value);
    }

    [TestMethod]
    public void CreateAuthorization_CurlsOwnEmptyUserWithAPassword_Answers()
    {
        DigestAuthenticator authenticator = new(Encoding.UTF8, () => "c");
        HttpAuthRequest request = new("GET", CurlUrl.Parse("http://127.0.0.1/"), "/", new NetworkCredential(string.Empty, "pw"), null, HttpAuthSchemes.Digest, IsProxy: false);

        string? value = authenticator.CreateAuthorization(request, ["Digest realm=\"r\", nonce=\"n\""]);

        StringAssert.StartsWith(value, "Digest username=\"\", realm=\"r\"", StringComparison.Ordinal);
    }
}
