namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins EXT-162: the <c>-H</c> refusal of the cloud-storage schemes looks only at the headers <c>-H</c> gave, never at
/// those an extension's transfer hook added (<c>--otel-endpoint</c>, <c>--content-digest</c>, <c>--client-hints</c>) (ADR-1556).
/// </summary>
[TestClass]
public sealed class FitnessExt162Tests
{
    [TestMethod]
    public void RefusalOf_OnlyHeadersAnExtensionAdded_IsNull() =>
        Assert.IsNull(RequestHeaderOptionRefusal.RefusalOf(Context(new HttpRequestOptions { Headers = ["traceparent: 00-a-b-01", "Content-Digest: x"], ExtensionHeaderCount = 2 })));

    [TestMethod]
    public void RefusalOf_ExtensionHeadersBesideACustomHeader_StillNamesHeaderOption() =>
        Assert.AreEqual(
            "s3:// does not support -H; it signs its own request headers and sends no custom ones",
            RequestHeaderOptionRefusal.RefusalOf(Context(new HttpRequestOptions { Headers = ["X-Custom: 1", "traceparent: 00-a-b-01"], ExtensionHeaderCount = 1 })));

    private static TransferContext Context(HttpRequestOptions http) =>
        new() { Url = CurlUrl.Parse("s3://bkt/obj"), Output = new MemoryStream(), Http = http };
}
