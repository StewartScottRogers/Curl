using System.Net;
using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Pins the <c>-v</c> line curl 8.24.0's Schannel build writes before exit 94 for a Digest challenge or user name SSPI
/// refuses (measured on Windows, STD-563).
/// </summary>
[TestClass]
public sealed class DigestSspiRefusalLineTests
{
    [TestMethod]
    [DataRow("Digest realm=\"r\"", "user", "SEC_E_INVALID_TOKEN (0x80090308)", DisplayName = "no nonce")]
    [DataRow("Digest realm=\"r\", nonce=\"n\", qop=\"auth\"", "a\u0001b", "SEC_E_INVALID_TOKEN (0x80090308)", DisplayName = "a control character in the user")]
    [DataRow("Digest realm=\"r\", nonce=\"n\", algorithm=FOO", "user", "SEC_E_QOP_NOT_SUPPORTED (0x8009030a)")]
    [DataRow("Digest realm=\"r\", nonce=\"n\", qop=\"auth-int\"", "user", "SEC_E_QOP_NOT_SUPPORTED (0x8009030a)")]
    [DataRow("Digest realm=\"r\", nonce=\"n\", junk", "user", "SEC_E_ILLEGAL_MESSAGE (0x80090326)")]
    public void CreateAuthorization_SspiBuildRefusal_WritesTheSspiStatusLine(string challenge, string user, string status)
    {
        var events = new RecordingInfoEvents();
        var authenticator = new DigestAuthenticator(Encoding.UTF8, () => "c", matchesSspiBuild: true);
        var request = new HttpAuthRequest("GET", CurlUrl.Parse("http://127.0.0.1/x"), "/x", new NetworkCredential(user, "pass"), null, HttpAuthSchemes.Digest, IsProxy: true) { Events = events };

        Assert.ThrowsExactly<HttpAuthenticationFailedException>(() => authenticator.CreateAuthorization(request, [challenge]));

        Assert.HasCount(1, events.Info);
        Assert.StartsWith($"schannel: InitializeSecurityContext failed: {status} - ", events.Info[0], StringComparison.Ordinal);
    }
}
