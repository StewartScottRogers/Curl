using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// STD-600: where the engine matches curl's Schannel build, a parameter of a Digest challenge with an empty value is
/// read as SSPI reads it (measured 2026-12-24 with curl 8.24.0 on Windows): a quoted empty one is ignored, a
/// <c>nonce</c> excepted, and an unquoted one is refused.
/// </summary>
[TestClass]
public sealed class FitnessStd600DigestEmptyValueTests
{
    private const string Plain = "Digest username=\"joe\",realm=\"r\",nonce=\"n1\",uri=\"/a\",response=R";

    private const string WithAuth = "Digest username=\"joe\",realm=\"r\",nonce=\"n1\",uri=\"/a\",cnonce=\"c\",nc=00000001,response=R,qop=\"auth\"";

    [TestMethod]
    [DataRow("qop=\"\"", Plain, DisplayName = "empty qop")]
    [DataRow("qop=\"auth\", qop=\"\"", WithAuth, DisplayName = "empty qop after auth")]
    [DataRow("algorithm=\"\"", Plain, DisplayName = "empty algorithm")]
    [DataRow("opaque=\"\"", Plain, DisplayName = "empty opaque")]
    [DataRow("opaque=\"o\", opaque=\"\"", Plain + ",opaque=\"o\"", DisplayName = "empty opaque after one")]
    [DataRow("foo=\"\", charset=\"\"", Plain, DisplayName = "empty unknown and charset")]
    public void CreateAuthorization_SspiBuildQuotedEmptyValue_IgnoresTheParameter(string parameters, string expected)
    {
        string? value = Answer("Digest realm=\"r\", nonce=\"n1\", " + parameters);

        Assert.AreEqual(expected, Regex.Replace(value!, "response=\"[0-9a-f]{32}\"", "response=R"));
    }

    [TestMethod]
    [DataRow("Digest realm=\"r\", nonce=\"\"", DisplayName = "empty nonce")]
    [DataRow("Digest realm=\"r\", nonce=\"\", nonce=\"n1\"", DisplayName = "empty nonce and another")]
    [DataRow("Digest realm=\"r\", nonce=", DisplayName = "unquoted empty nonce")]
    [DataRow("Digest realm=\"r\", qop=, nonce=\"n1\"", DisplayName = "unquoted empty qop")]
    [DataRow("Digest realm=\"r\", foo=  , nonce=\"n1\"", DisplayName = "unquoted empty unknown")]
    [DataRow("Digest realm=, nonce=\"n1\"", DisplayName = "unquoted empty realm")]
    public void CreateAuthorization_SspiBuildEmptyValueSspiRefuses_FailsWithExit94(string challenge)
    {
        HttpAuthenticationFailedException failure = Assert.ThrowsExactly<HttpAuthenticationFailedException>(() => Answer(challenge));

        Assert.AreEqual(CurlExitCode.AuthError, failure.ExitCode);
    }

    private static string? Answer(string challenge) =>
        new DigestAuthenticator(Encoding.Latin1, () => "c", matchesSspiBuild: true).CreateAuthorization(
            new HttpAuthRequest("GET", CurlUrl.Parse("http://127.0.0.1/a"), "/a", new NetworkCredential("joe", "secret"), null, HttpAuthSchemes.Digest, IsProxy: false),
            [challenge]);
}
