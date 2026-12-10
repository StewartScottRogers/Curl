using Curl.Extension.OpenTelemetry.Otlp;

namespace Curl.Extension.OpenTelemetry.UnitTests;

/// <summary>EXT-192: <c>url.full</c> must not carry OAuth or API-key query values (RFC 6750 section 2.3, ADR-1593).</summary>
[TestClass]
public sealed class FitnessExt192Tests
{
    [TestMethod]
    public void Redacted_TheUrlOfTheFinding_RedactsTheAccessTokenAndTheClientSecret()
    {
        Assert.AreEqual(
            "https://127.0.0.1:27011/k6?access_token=REDACTED&client_secret=REDACTED&sig=REDACTED",
            OtlpHttpClientSpan.Redacted("https://127.0.0.1:27011/k6?access_token=AT1SECRET&client_secret=CS1&sig=S"));
    }

    [TestMethod]
    [DataRow("refresh_token=R", "refresh_token=REDACTED")]
    [DataRow("ID_TOKEN=I", "ID_TOKEN=REDACTED")]
    [DataRow("api_key=K", "api_key=REDACTED")]
    [DataRow("apikey=K", "apikey=REDACTED")]
    [DataRow("password=P", "password=REDACTED")]
    [DataRow("token_type=bearer", "token_type=bearer")]
    public void Redacted_ACredentialQueryKey_RedactsItsValueAndKeepsOtherKeys(string parameter, string expected)
    {
        Assert.AreEqual("http://h/p?" + expected + "&q=1", OtlpHttpClientSpan.Redacted("http://h/p?" + parameter + "&q=1"));
    }
}
