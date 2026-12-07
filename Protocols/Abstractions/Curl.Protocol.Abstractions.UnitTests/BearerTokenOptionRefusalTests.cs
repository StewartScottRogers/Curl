namespace Curl.Protocol.Abstractions;

/// <summary>
/// Checks that <see cref="BearerTokenOptionRefusal"/> refuses a transfer carrying <c>--oauth2-bearer</c> with a message
/// naming it, and lets through one that carries none (EXT-170).
/// </summary>
[TestClass]
public sealed class BearerTokenOptionRefusalTests
{
    [TestMethod]
    public void RefusalOf_BearerToken_NamesBearerOption() =>
        Assert.AreEqual(
            "oci:// does not support --oauth2-bearer; it signs its own requests and sends no bearer token",
            BearerTokenOptionRefusal.RefusalOf(Context(new HttpRequestOptions { BearerToken = "TOK" })));

    [TestMethod]
    public void RefusalOf_NoToken_IsNull() =>
        Assert.IsNull(BearerTokenOptionRefusal.RefusalOf(Context(new HttpRequestOptions())));

    [TestMethod]
    public void RefusalOf_NoHttpOptions_IsNull() =>
        Assert.IsNull(BearerTokenOptionRefusal.RefusalOf(Context(null)));

    private static TransferContext Context(HttpRequestOptions? http) =>
        new() { Url = CurlUrl.Parse("oci://registry.example/repo:tag"), Output = new MemoryStream(), Http = http };
}
