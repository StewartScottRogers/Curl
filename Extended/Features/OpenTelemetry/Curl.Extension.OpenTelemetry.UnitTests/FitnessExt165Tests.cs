using Curl.Extension.OpenTelemetry.Otlp;
using Curl.Extension.OpenTelemetry.TraceContext;

namespace Curl.Extension.OpenTelemetry.UnitTests;

/// <summary>EXT-165: <c>url.full</c> must not carry presigned-URL or SAS signatures (semantic conventions, "url.full").</summary>
[TestClass]
public sealed class FitnessExt165Tests
{
    [TestMethod]
    public void Redacted_ThePresignedUrlOfTheFinding_RedactsEverySignatureValueAndKeepsEveryKey()
    {
        var url = "https://u:pw@127.0.0.1:27001/b/k?X-Amz-Credential=AKIA&X-Amz-Signature=SECRETSIG&sig=AZSIG&X-Goog-Signature=GSIG&Signature=S2&AWSAccessKeyId=AK";

        Assert.AreEqual(
            "https://REDACTED:REDACTED@127.0.0.1:27001/b/k?X-Amz-Credential=REDACTED&X-Amz-Signature=REDACTED&sig=REDACTED&X-Goog-Signature=REDACTED&Signature=REDACTED&AWSAccessKeyId=REDACTED",
            OtlpHttpClientSpan.Redacted(url));
    }

    [TestMethod]
    [DataRow("az://127.0.0.1:27001/acct/ctr/b?sv=2020&sig=AZSIG2", "az://127.0.0.1:27001/acct/ctr/b?sv=2020&sig=REDACTED", DisplayName = "a SAS sig")]
    [DataRow("http://h/p?X-Amz-Security-Token=TOK%2B1&a=b%20c", "http://h/p?X-Amz-Security-Token=REDACTED&a=b%20c", DisplayName = "the token; other parameters are not re-encoded")]
    [DataRow("http://h/p?SIG=x&flag&sig", "http://h/p?SIG=REDACTED&flag&sig", DisplayName = "case-insensitive key; a key with no value stays")]
    [DataRow("http://h/p?signature=a=b&c=d#sig=frag", "http://h/p?signature=REDACTED&c=d#sig=REDACTED", DisplayName = "a fragment parameter too (ADR-1689)")]
    [DataRow("http://h/p?sigx=1&xsig=2&q=sig", "http://h/p?sigx=1&xsig=2&q=sig", DisplayName = "only whole keys match")]
    [DataRow("http://h/p#sig=1", "http://h/p#sig=REDACTED", DisplayName = "a fragment with no query (ADR-1689)")]
    [DataRow("http://h/p?", "http://h/p?", DisplayName = "an empty query")]
    public void Redacted_QueryValues_RedactsOnlyTheListedKeys(string url, string expected)
    {
        Assert.AreEqual(expected, OtlpHttpClientSpan.Redacted(url));
    }

    [TestMethod]
    public void For_ASignedUrl_ExportsItsUrlFullRedacted()
    {
        var context = new TransferContext { Url = CurlUrl.Parse("https://h/b?sig=S&v=1"), Output = Stream.Null, Http = new HttpRequestOptions() };
        var sent = new TraceParent("4bf92f3577b34da6a3ce929d0e0e4736", "00f067aa0ba902b7", "01");

        var span = OtlpHttpClientSpan.For(sent, context, TransferResult.Success(0), DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch);

        Assert.AreEqual(OtlpAttribute.String("url.full", "https://h/b?sig=REDACTED&v=1"), span.Attributes[1]);
    }
}
