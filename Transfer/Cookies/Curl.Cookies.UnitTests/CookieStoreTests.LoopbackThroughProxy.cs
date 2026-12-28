using Curl.Cookies.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Cookies;

/// <summary>
/// Pins curl 8.24.0's <c>Curl_secure_context</c> (BL-6762): <c>localhost</c>, <c>127.0.0.1</c> and <c>::1</c> are a
/// secure context for <c>Secure</c> cookies only when the request did not go through a proxy, tested upstream by
/// test392 and test382.
/// </summary>
public sealed partial class CookieStoreTests
{
    private const string SecureCookie = "foobar=name; path=/; secure";

    [TestMethod]
    [DataRow("http://localhost/392")]
    [DataRow("http://LOCALHOST/392")]
    [DataRow("http://127.0.0.1/392")]
    [DataRow("http://[::1]/392")]
    public void StoreFromResponse_SecureCookieFromLoopbackWithoutProxy_StoresAndSendsIt(string url)
    {
        CurlUrl loopback = CurlUrl.Parse(url);
        CookieStore store = new();

        int stored = store.StoreFromResponse(loopback, SecureCookie, 0, Now, NoTransferEvents.Instance);

        Assert.AreEqual(1, stored);
        Assert.AreEqual("foobar=name", store.GetCookieHeader(loopback, secure: false, Now, NoTransferEvents.Instance));
    }

    [TestMethod]
    [DataRow("http://localhost/392")]
    [DataRow("http://LOCALHOST/392")]
    [DataRow("http://127.0.0.1/392")]
    [DataRow("http://[::1]/392")]
    public void StoreFromResponse_SecureCookieFromLoopbackThroughProxy_IsRefusedAsNotSecure(string url)
    {
        CurlUrl loopback = CurlUrl.Parse(url);
        CookieStore store = new();
        RecordingTransferEvents events = new();

        int stored = store.StoreFromResponse(loopback, SecureCookie, 0, Now, events, usedProxy: true);

        Assert.AreEqual(0, stored);
        CollectionAssert.AreEqual(new[] { "skipped cookie because not 'secure'" }, events.Info);
        Assert.IsNull(store.GetCookieHeader(loopback, secure: false, Now, NoTransferEvents.Instance));
    }

    [TestMethod]
    public void GetCookieHeader_SecureCookieStoredWithoutProxy_IsWithheldFromALoopbackRequestThroughAProxy()
    {
        CurlUrl loopback = CurlUrl.Parse("http://localhost/392");
        CookieStore store = new();
        store.StoreFromResponse(loopback, SecureCookie, 0, Now, NoTransferEvents.Instance);

        string? throughProxy = store.GetCookieHeader(loopback, secure: false, Now, NoTransferEvents.Instance, usedProxy: true);
        string? storedOnlyThroughProxy = ((ICookieStore)store).GetStoredCookieHeader(loopback, secure: false, Now, NoTransferEvents.Instance, usedProxy: true);

        Assert.IsNull(throughProxy);
        Assert.IsNull(storedOnlyThroughProxy);
    }

    [TestMethod]
    public void GetCookieHeader_SecureCookieOverTlsThroughProxy_StillSendsIt()
    {
        CurlUrl https = CurlUrl.Parse("https://localhost/392");
        CookieStore store = new();

        int stored = store.StoreFromResponse(https, SecureCookie, 0, Now, NoTransferEvents.Instance, usedProxy: true);

        Assert.AreEqual(1, stored);
        Assert.AreEqual("foobar=name", store.GetCookieHeader(https, secure: true, Now, NoTransferEvents.Instance, usedProxy: true));
    }
}
