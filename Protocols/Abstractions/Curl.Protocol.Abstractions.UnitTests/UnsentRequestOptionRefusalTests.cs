namespace Curl.Protocol.Abstractions;

/// <summary>
/// Checks that <see cref="UnsentRequestOptionRefusal"/> names the first of <c>-z</c>, <c>-b</c>, <c>-A</c> and <c>-e</c>
/// a transfer carries, and lets through one that carries none (EXT-170).
/// </summary>
[TestClass]
public sealed class UnsentRequestOptionRefusalTests
{
    [TestMethod]
    public void RefusalOf_TimeCondition_NamesTimeCondOption() =>
        StringAssert.Contains(UnsentRequestOptionRefusal.RefusalOf(Context(null, new TimeCondition(DateTimeOffset.UnixEpoch, TimeConditionKind.IfModifiedSince))), "s3:// does not support -z/--time-cond;");

    [TestMethod]
    public void RefusalOf_CookieString_NamesCookieOption() =>
        StringAssert.Contains(UnsentRequestOptionRefusal.RefusalOf(Context(new HttpRequestOptions { CookieStrings = "a=b" })), "does not support -b/--cookie;");

    [TestMethod]
    public void RefusalOf_CookieFile_NamesCookieOption() =>
        StringAssert.Contains(UnsentRequestOptionRefusal.RefusalOf(Context(new HttpRequestOptions { HasCookieFiles = true })), "does not support -b/--cookie;");

    [TestMethod]
    public void RefusalOf_UserAgent_NamesUserAgentOption() =>
        StringAssert.Contains(UnsentRequestOptionRefusal.RefusalOf(Context(new HttpRequestOptions { UserAgent = "ua/1" })), "does not support -A/--user-agent;");

    [TestMethod]
    public void RefusalOf_EmptyUserAgent_IsNull() =>
        Assert.IsNull(UnsentRequestOptionRefusal.RefusalOf(Context(new HttpRequestOptions { UserAgent = string.Empty })));

    [TestMethod]
    public void RefusalOf_Referer_NamesRefererOption() =>
        StringAssert.Contains(UnsentRequestOptionRefusal.RefusalOf(Context(new HttpRequestOptions { Referer = "http://ref/" })), "does not support -e/--referer;");

    [TestMethod]
    public void RefusalOf_AutoReferer_NamesRefererOption() =>
        StringAssert.Contains(UnsentRequestOptionRefusal.RefusalOf(Context(new HttpRequestOptions { AutoReferer = true })), "does not support -e/--referer;");

    [TestMethod]
    public void RefusalOf_NoneOfThem_IsNull() =>
        Assert.IsNull(UnsentRequestOptionRefusal.RefusalOf(Context(new HttpRequestOptions())));

    [TestMethod]
    public void RefusalOf_NoHttpOptions_IsNull() =>
        Assert.IsNull(UnsentRequestOptionRefusal.RefusalOf(Context(null)));

    [TestMethod]
    public void RefusalOf_AppendUpload_NamesAppendOption() =>
        StringAssert.Contains(UnsentRequestOptionRefusal.RefusalOf(new TransferContext { Url = CurlUrl.Parse("s3://bkt/obj"), Output = new MemoryStream(), Upload = new MemoryStream(), Append = true }), "s3:// does not support -a/--append;");

    [TestMethod]
    public void RefusalOf_AppendWithoutUpload_IsNull() =>
        Assert.IsNull(UnsentRequestOptionRefusal.RefusalOf(new TransferContext { Url = CurlUrl.Parse("s3://bkt/obj"), Output = new MemoryStream(), Append = true }));

    [TestMethod]
    public void RefusalOf_Compressed_NamesCompressedOption() =>
        Assert.AreEqual(
            "s3:// does not support --compressed; it writes the object's bytes as stored and decodes no Content-Encoding",
            UnsentRequestOptionRefusal.RefusalOf(Context(new HttpRequestOptions { Compressed = true })));

    private static TransferContext Context(HttpRequestOptions? http, TimeCondition? timeCondition = null) =>
        new() { Url = CurlUrl.Parse("s3://bkt/obj"), Output = new MemoryStream(), Http = http, TimeCondition = timeCondition };
}
