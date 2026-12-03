namespace Curl.Protocol.Abstractions;

/// <summary>
/// Checks that <see cref="RequestBodyOptionRefusal"/> refuses a transfer carrying <c>-d</c>, <c>--json</c> or <c>-F</c> data
/// with a message naming <c>-T</c>, and lets through one that carries none (ADR-1533).
/// </summary>
[TestClass]
public sealed class RequestBodyOptionRefusalTests
{
    private const string Expected = "s3:// does not support -d, --data-binary, -F or --json; it sends no request body, use -T to upload";

    [TestMethod]
    public void RefusalOf_PostData_NamesUpload() =>
        Assert.AreEqual(Expected, RequestBodyOptionRefusal.RefusalOf(Context(null, new byte[] { 1 })));

    [TestMethod]
    public void RefusalOf_EmptyPostData_NamesUpload() =>
        Assert.AreEqual(Expected, RequestBodyOptionRefusal.RefusalOf(Context(null, ReadOnlyMemory<byte>.Empty)));

    [TestMethod]
    public void RefusalOf_HttpBody_NamesUpload() =>
        Assert.AreEqual(Expected, RequestBodyOptionRefusal.RefusalOf(Context(new HttpRequestOptions { Body = new BytesBody(new byte[] { 1 }, "text/plain") })));

    [TestMethod]
    public void RefusalOf_HttpOptionsWithoutBody_IsNull() =>
        Assert.IsNull(RequestBodyOptionRefusal.RefusalOf(Context(new HttpRequestOptions())));

    [TestMethod]
    public void RefusalOf_NoBodyAndNoHttpOptions_IsNull() =>
        Assert.IsNull(RequestBodyOptionRefusal.RefusalOf(Context(null)));

    private static TransferContext Context(HttpRequestOptions? http, ReadOnlyMemory<byte>? postData = null) =>
        new() { Url = CurlUrl.Parse("s3://bkt/obj"), Output = new MemoryStream(), Http = http, PostData = postData };
}
