using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-179 (BL-6584, ADR-1571): a response fetched with an API-key request header (<c>X-Api-Key</c>,
/// <c>Ocp-Apim-Subscription-Key</c>, ...) is not served to a request with another key or none, so that request reaches the
/// origin; a repeat with the same key still hits. Every request header field is keyed except the few known to carry no
/// credential.
/// </summary>
[TestClass]
public sealed class FitnessExt179Tests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext179-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("X-Api-Key")]
    [DataRow("Ocp-Apim-Subscription-Key")]
    [DataRow("Api-Key")]
    [DataRow("X-Auth-Token")]
    [DataRow("Cookie")]
    public async Task ExecuteAsync_AResponseFetchedWithAnApiKeyHeader_IsNotServedToAnotherKeyOrNoneButIsToTheSameKey(string field)
    {
        await GetAsync(field + ": alicekey");

        Assert.IsTrue(await ReachesOriginAsync(field + ": WRONG"), "a wrong key reaches the origin");
        Assert.IsTrue(await ReachesOriginAsync(), "no key reaches the origin");
        Assert.IsFalse(await ReachesOriginAsync(field + ": alicekey"), "the same key hits the cache");
        Assert.IsFalse(await ReachesOriginAsync(field.ToUpperInvariant() + ":   alicekey"), "the field name's case and the value's spacing do not matter");
    }

    [TestMethod]
    public async Task ExecuteAsync_AResponseFetchedWithNoHeader_IsNotServedToARequestWithAnApiKey()
    {
        await GetAsync();

        Assert.IsTrue(await ReachesOriginAsync("X-Api-Key: alicekey"));
    }

    [TestMethod]
    public async Task ExecuteAsync_HeaderFieldsKnownToCarryNoCredential_DoNotChangeTheKey()
    {
        await GetAsync();

        Assert.IsFalse(await ReachesOriginAsync(
            "Accept: application/json", "Accept-Charset: utf-8", "Accept-Encoding: gzip", "Accept-Language: en",
            "Pragma: x", "Connection: close", "Keep-Alive: timeout=5", "TE: trailers", "User-Agent: probe/1", "Referer: http://r/"));
    }

    [TestMethod]
    public async Task ExecuteAsync_TheOrderOfTheKeyedHeaders_DoesNotChangeTheKey()
    {
        await GetAsync("X-Api-Key: a", "X-Tenant: t");

        Assert.IsFalse(await ReachesOriginAsync("X-Tenant: t", "X-Api-Key: a"));
    }

    [TestMethod]
    public async Task ExecuteAsync_TheCacheDirectory_HoldsNoApiKeyInClear()
    {
        await GetAsync("X-Api-Key: alice-s3cr3t-key");

        var everything = string.Concat(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetFileName(file) + Encoding.Latin1.GetString(File.ReadAllBytes(file))));
        Assert.IsFalse(everything.Contains("alice-s3cr3t-key", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void CredentialMaterialOf_LabelsEachKeyedHeaderByItsLowerCasedName_AndLeavesTheUnkeyedOnesOut()
    {
        var context = Context();

        var material = CacheableRequest.CredentialMaterialOf(context, new HttpRequestOptions
        {
            Headers = ["X-Tenant: t", "Accept: */*", "authorization: Basic YQ==", "X-Api-Key: k", "X-Removed;"],
        });

        Assert.AreEqual("authorization=Basic YQ==\nheader.x-api-key=k\nheader.x-tenant=t", material);
        Assert.IsNull(CacheableRequest.CredentialMaterialOf(context, new HttpRequestOptions { Headers = ["User-Agent: u", "Cache-Control: no-cache"] }));
    }

    private ExtensionOptionValues Options() =>
        new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = Path.Combine(_directory, "cache") });

    private async Task GetAsync(params string[] headers) =>
        await HttpCacheExtension.HookFor(Options())!.ExecuteAsync(Context(headers), async given =>
        {
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: max-age=600\r\n\r\n"));
            await given.Output.WriteAsync("hit-1"u8.ToArray());
            return TransferResult.Success(5) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=600")] },
            };
        });

    /// <summary>True when the request was not answered from the cache.</summary>
    private async Task<bool> ReachesOriginAsync(params string[] headers)
    {
        var reached = false;
        await HttpCacheExtension.HookFor(Options())!.ExecuteAsync(Context(headers), given =>
        {
            reached = true;
            return ValueTask.FromResult(TransferResult.Success(0));
        });
        return reached;
    }

    private static TransferContext Context(params string[] headers) => new()
    {
        Url = CurlUrl.Parse("https://127.0.0.1:47001/cache/a1"),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
        Http = new HttpRequestOptions { Headers = headers },
        TimeProvider = new FixedTimeProvider(Noon.AddSeconds(1)),
    };
}
