using Curl.Extension.OpenTelemetry.Otlp;

namespace Curl.Extension.OpenTelemetry.UnitTests;

/// <summary>EXT-207: <c>url.full</c> redacts <c>code</c>, <c>key</c>, <c>token</c>, <c>secret</c> and <c>Access-Token</c>, ignoring case and separators.</summary>
[TestClass]
public sealed class FitnessExt207Tests
{
    [TestMethod]
    public void Redacted_TheUrlOfTheFinding_RedactsEveryCredentialKey()
    {
        Assert.AreEqual(
            "https://127.0.0.1:27011/k1?ACCESS_TOKEN=REDACTED&Access-Token=REDACTED&code=REDACTED&key=REDACTED&token=REDACTED&secret=REDACTED",
            OtlpHttpClientSpan.Redacted("https://127.0.0.1:27011/k1?ACCESS_TOKEN=U&Access-Token=D&code=C&key=K&token=T&secret=S"));
    }

    [TestMethod]
    public void Redacted_AKeyThatOnlyContainsACredentialWord_KeepsItsValue()
    {
        Assert.AreEqual("https://h/p?keyboard=1&codec=2", OtlpHttpClientSpan.Redacted("https://h/p?keyboard=1&codec=2"));
    }
}
