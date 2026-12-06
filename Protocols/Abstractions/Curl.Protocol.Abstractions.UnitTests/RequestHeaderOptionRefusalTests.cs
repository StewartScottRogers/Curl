namespace Curl.Protocol.Abstractions;

/// <summary>
/// Checks that <see cref="RequestHeaderOptionRefusal"/> refuses a transfer carrying <c>-H</c> headers with a message
/// naming <c>-H</c>, and lets through one that carries none (EXT-156).
/// </summary>
[TestClass]
public sealed class RequestHeaderOptionRefusalTests
{
    [TestMethod]
    public void RefusalOf_CustomHeader_NamesHeaderOption() =>
        Assert.AreEqual(
            "s3:// does not support -H; it signs its own request headers and sends no custom ones",
            RequestHeaderOptionRefusal.RefusalOf(Context(new HttpRequestOptions { Headers = ["X-Custom: 1"] })));

    [TestMethod]
    public void RefusalOf_NoHeaders_IsNull() =>
        Assert.IsNull(RequestHeaderOptionRefusal.RefusalOf(Context(new HttpRequestOptions())));

    [TestMethod]
    public void RefusalOf_NoHttpOptions_IsNull() =>
        Assert.IsNull(RequestHeaderOptionRefusal.RefusalOf(Context(null)));

    private static TransferContext Context(HttpRequestOptions? http) =>
        new() { Url = CurlUrl.Parse("s3://bkt/obj"), Output = new MemoryStream(), Http = http };
}
