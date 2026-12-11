using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-210 (BL-6707, ADR-1614): a <c>private</c> response fetched with <c>-b s=1</c> is not served to
/// <c>-b s=2</c> or to a request with no cookie, so each reaches the origin, while a repeat with <c>-b s=1</c> still hits;
/// a transfer that reads a <c>-b</c> cookie file is neither answered from the cache nor stored in it.
/// </summary>
[TestClass]
public sealed class FitnessExt210Tests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext210-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public async Task ExecuteAsync_APrivateResponseFetchedWithOneCookieString_IsNotServedToAnotherCookieStringOrNoneButIsToTheSame()
    {
        Assert.IsTrue(await ReachesOriginAsync(new HttpRequestOptions { CookieStrings = "s=1" }), "the first -b s=1 reaches the origin");
        Assert.IsTrue(await ReachesOriginAsync(new HttpRequestOptions { CookieStrings = "s=2" }), "-b s=2 reaches the origin");
        Assert.IsTrue(await ReachesOriginAsync(new HttpRequestOptions()), "no cookie reaches the origin");
        Assert.IsFalse(await ReachesOriginAsync(new HttpRequestOptions { CookieStrings = "s=1" }), "a repeat of -b s=1 hits the cache");
    }

    [TestMethod]
    public async Task ExecuteAsync_ATransferWithACookieFile_IsNeitherAnsweredFromNorStoredInTheCache()
    {
        var jar = new HttpRequestOptions { HasCookieFiles = true };

        Assert.IsTrue(await ReachesOriginAsync(jar), "the first jar run reaches the origin");
        Assert.IsTrue(await ReachesOriginAsync(jar), "a second jar run reaches the origin");
        Assert.IsTrue(await ReachesOriginAsync(new HttpRequestOptions()), "nothing was stored for an anonymous request to hit");
    }

    [TestMethod]
    public void CredentialMaterialOf_CookieStrings_AreKeyedOnlyWhenTheRequestSendsThem()
    {
        var context = Context(new HttpRequestOptions());

        Assert.AreEqual("cookie=s=1; t=2", CacheableRequest.CredentialMaterialOf(context, new HttpRequestOptions { CookieStrings = "s=1; t=2" }));
        Assert.IsNull(CacheableRequest.CredentialMaterialOf(context, new HttpRequestOptions { CookieStrings = "s=1", SendsCookieStrings = false }));
        Assert.IsNull(CacheableRequest.CredentialMaterialOf(context, new HttpRequestOptions { CookieStrings = string.Empty }));
    }

    private ExtensionOptionValues Options() =>
        new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = Path.Combine(_directory, "cache") });

    /// <summary>True when the request was not answered from the cache; the origin answers <c>private, max-age=600</c>.</summary>
    private async Task<bool> ReachesOriginAsync(HttpRequestOptions http)
    {
        var reached = false;
        await HttpCacheExtension.HookFor(Options())!.ExecuteAsync(Context(http), async given =>
        {
            reached = true;
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: private, max-age=600\r\nETag: \"c1\"\r\n\r\n"));
            await given.Output.WriteAsync("private"u8.ToArray());
            return TransferResult.Success(7) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "private, max-age=600"), new("ETag", "\"c1\"")] },
            };
        });
        return reached;
    }

    private static TransferContext Context(HttpRequestOptions http) => new()
    {
        Url = CurlUrl.Parse("https://127.0.0.1:27011/cache/private"),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
        Http = http,
        TimeProvider = new FixedTimeProvider(Noon),
    };
}
