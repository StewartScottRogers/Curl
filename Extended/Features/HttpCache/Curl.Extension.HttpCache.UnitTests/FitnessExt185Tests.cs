using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-185 (BL-6590): a download over a storage scheme (<c>s3</c>, <c>gs</c>, <c>az</c>, <c>abfs</c>,
/// <c>abfss</c>, <c>oci</c>) is not stored in the <c>--cache-dir</c> directory, which ADR-1069 scopes to <c>http</c> and
/// <c>https</c>; an <c>https</c> download is still stored and served.
/// </summary>
[TestClass]
public sealed class FitnessExt185Tests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext185-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("s3://bkt/cc/y")]
    [DataRow("gs://bkt/cc/y")]
    [DataRow("az://acct/cont/y")]
    [DataRow("abfs://cont@acct.dfs.core.windows.net/y")]
    [DataRow("abfss://cont@acct.dfs.core.windows.net/y")]
    [DataRow("oci://ns/bkt/y")]
    public async Task ExecuteAsync_AStorageSchemeDownload_StoresNothingAndReachesTheOriginEachTime(string url)
    {
        await GetAsync(url);

        Assert.AreEqual(0, Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories).Count());
        Assert.IsTrue(await ReachesOriginAsync(url));
    }

    [TestMethod]
    [DataRow("https://127.0.0.1:47001/cc/y")]
    [DataRow("HTTP://127.0.0.1:47001/cc/y")]
    public async Task ExecuteAsync_AnHttpOrHttpsDownload_IsStoredAndServed(string url)
    {
        await GetAsync(url);

        Assert.IsTrue(Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories).Any());
        Assert.IsFalse(await ReachesOriginAsync(url));
    }

    private ExtensionOptionValues Options() =>
        new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = Path.Combine(_directory, "cache") });

    private async Task GetAsync(string url) =>
        await HttpCacheExtension.HookFor(Options())!.ExecuteAsync(Context(url), async given =>
        {
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: max-age=600\r\n\r\n"));
            await given.Output.WriteAsync("body"u8.ToArray());
            return TransferResult.Success(4) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=600")] },
            };
        });

    private async Task<bool> ReachesOriginAsync(string url)
    {
        var reached = false;
        await HttpCacheExtension.HookFor(Options())!.ExecuteAsync(Context(url), _ =>
        {
            reached = true;
            return ValueTask.FromResult(TransferResult.Success(0));
        });
        return reached;
    }

    private static TransferContext Context(string url) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
        Http = new HttpRequestOptions(),
        TimeProvider = new FixedTimeProvider(Noon.AddSeconds(1)),
    };
}
