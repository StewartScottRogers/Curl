namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins <see cref="HttpNegotiateConnectionState.NegotiateTokenIn" />: curl 8.24.0 reads a challenge
/// header value comma by comma, so Negotiate is found after other challenges (STD-527).
/// </summary>
[TestClass]
public sealed class HttpNegotiateChallengeTokenTests
{
    [TestMethod]
    [DataRow("Negotiate", "")]
    [DataRow("negotiate abc=", "abc=")]
    [DataRow("Basic realm=\"x\", Negotiate", "")]
    [DataRow("Negotiate, Basic realm=\"x\"", "")]
    [DataRow("Basic realm=\"x\",  NEGOTIATE YII= ", "YII=")]
    [DataRow("Negotiated", null)]
    [DataRow("Basic realm=\"x\"", null)]
    [DataRow("", null)]
    public void NegotiateTokenIn_HeaderValue_GivesTheNegotiateChallengesToken(string headerValue, string? expected) =>
        Assert.AreEqual(expected, HttpNegotiateConnectionState.NegotiateTokenIn(headerValue));
}
