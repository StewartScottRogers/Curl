using Curl.Protocol.Abstractions;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>A reused redirect reports the <c>-w %{redirect_url}</c> its download did (BL-7506).</summary>
[TestClass]
public sealed class HttpCacheRedirectUrlTests
{
    private const string Url = "http://h/a/b";
    private const string Target = "http://h/a/n";

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("httpcache-redirect-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public async Task ExecuteAsync_AHitOfAStoredRedirect_ReportsTheDownloadsRedirectUrl()
    {
        var transfer = new HookedCacheTransfer(_directory);
        transfer.Replies["/a/b"] = ["301", "moved", HookedCacheTransfer.Fresh, "Location: n"];
        transfer.RedirectUrls["/a/b"] = Target;

        var download = await transfer.RunAsync(Url);
        var hit = await transfer.RunAsync(Url);

        Assert.HasCount(1, transfer.Requests);
        Assert.AreEqual(Target, download.Result.Report!.RedirectUrl);
        Assert.AreEqual(Target, hit.Result.Report!.RedirectUrl);
    }

    [TestMethod]
    public async Task ExecuteAsync_ARevalidatedRedirect_ReportsTheStoredRedirectUrl()
    {
        var transfer = new HookedCacheTransfer(_directory);
        transfer.Replies["/a/b"] = ["301", "moved", "Cache-Control: no-cache", "ETag: \"1\"", "Location: n"];
        transfer.RedirectUrls["/a/b"] = Target;
        await transfer.RunAsync(Url);
        transfer.Replies["/a/b"] = ["304", "", "ETag: \"1\""];
        transfer.RedirectUrls.Clear();

        var revalidated = await transfer.RunAsync(Url);

        Assert.AreEqual(Target, revalidated.Result.Report!.RedirectUrl);
    }

    [TestMethod]
    public void Decode_AnEntryWithoutARedirectUrl_HasNone()
    {
        var stored = new StoredResponse("HTTP/1.1 200 OK", 200, [], [], default, default);

        Assert.IsNull(StoredResponseEncoding.Decode(StoredResponseEncoding.Encode(stored))!.RedirectUrl);
    }
}
