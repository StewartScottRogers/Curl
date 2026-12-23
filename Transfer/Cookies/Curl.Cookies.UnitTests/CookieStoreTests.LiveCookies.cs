using Curl.Protocol.Abstractions;

namespace Curl.Cookies;

/// <summary>
/// Pins how a cookie file read after a response treats the cookies the response set, measured on curl 8.23.0 on
/// 2026-12-22 (STD-533, BL-7006, ADR-1732).
/// </summary>
public sealed partial class CookieStoreTests
{
    private const string OldSessionLine = "127.0.0.1\tFALSE\t/\tFALSE\t0\ts\told\n";

    [TestMethod]
    public void LoadCookieFile_NamesakeSetByAResponse_KeepsTheResponsesCookie()
    {
        CookieStore store = new();
        LoadOldSessionCookie(store);
        store.StoreFromResponse(Loopback, ["s=1; path=/"], Now, NoTransferEvents.Instance);

        LoadOldSessionCookie(store);

        Assert.AreEqual("s=1", store.GetCookieHeader(Loopback, false, Now));
    }

    [TestMethod]
    public void LoadCookieFile_NamesakeSetByACookieListLine_KeepsTheListsCookie()
    {
        CookieStore store = new();
        store.AddCookieListLine("127.0.0.1\tFALSE\t/\tFALSE\t0\ts\tlisted", Now, NoTransferEvents.Instance);

        LoadOldSessionCookie(store);

        Assert.AreEqual("s=listed", store.GetCookieHeader(Loopback, false, Now));
    }

    [TestMethod]
    public void LoadCookieFile_NamesakeReadFromAFile_ReplacesIt()
    {
        CookieStore store = new();
        LoadOldSessionCookie(store);

        using StringReader newer = new("127.0.0.1\tFALSE\t/\tFALSE\t0\ts\tkay\n");
        store.LoadCookieFile(newer, discardSessionCookies: false, Now);

        Assert.AreEqual("s=kay", store.GetCookieHeader(Loopback, false, Now));
    }

    [TestMethod]
    public void LoadCookieFile_AfterAResponseDeletedTheNamesake_LeavesItDeletedUntilTheNextLoad()
    {
        CookieStore store = new();
        LoadOldSessionCookie(store);
        store.StoreFromResponse(Loopback, ["s=1; path=/; max-age=0"], Now, NoTransferEvents.Instance);
        Assert.IsEmpty(store.Cookies);

        LoadOldSessionCookie(store);

        Assert.IsNull(store.GetCookieHeader(Loopback, false, Now));
        LoadOldSessionCookie(store);
        Assert.AreEqual("s=old", store.GetCookieHeader(Loopback, false, Now));
    }

    [TestMethod]
    public void LoadCookieFile_DeletedNamesakeAlreadyRemovedByASentHeader_LoadsTheFilesCookie()
    {
        CookieStore store = new();
        LoadOldSessionCookie(store);
        store.StoreFromResponse(Loopback, ["s=1; path=/; max-age=0"], Now, NoTransferEvents.Instance);
        Assert.IsNull(store.GetCookieHeader(Loopback, false, Now));

        LoadOldSessionCookie(store);

        Assert.AreEqual("s=old", store.GetCookieHeader(Loopback, false, Now));
    }

    private static void LoadOldSessionCookie(CookieStore store)
    {
        using StringReader reader = new(OldSessionLine);
        store.LoadCookieFile(reader, discardSessionCookies: false, Now);
    }
}
