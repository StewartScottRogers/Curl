using System.Text;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-289 (BL-7164, ADR-1811): a transfer whose cookie engine is on, which <c>-c</c> alone turns on, may
/// carry a cookie an earlier response of the run set, so it is neither answered from the cache nor stored in it.
/// </summary>
[TestClass]
public sealed class FitnessExt289Tests
{
    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext289-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow(null, DisplayName = "-c jar")]
    [DataRow("s=1", DisplayName = "-b s=1 -c jar")]
    public async Task ExecuteAsync_ALoggedInPageOfARunWithACookieJar_IsServedToNoOtherRequest(string? cookieStrings)
    {
        HttpRequestOptions jar = new() { MaySendStoredCookies = true, CookieStrings = cookieStrings };

        Assert.AreEqual("ALICE", await FetchAsync(jar, "ALICE"));

        Assert.AreEqual("anonymous", await FetchAsync(new HttpRequestOptions { CookieStrings = cookieStrings }, "anonymous"));
        Assert.AreEqual("BOB", await FetchAsync(jar, "BOB"), "an anonymous entry is not served to a logged-in run either");
    }

    /// <summary>The page the transfer gets: <paramref name="originPage" /> when it reaches the origin, else the cached one.</summary>
    private async Task<string> FetchAsync(HttpRequestOptions http, string originPage)
    {
        using MemoryStream output = new();
        TransferContext context = new() { Url = CurlUrl.Parse("https://127.0.0.1:27011/me"), Output = output, HeaderOutput = new MemoryStream(), Http = http };
        ExtensionOptionValues options = new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = Path.Combine(_directory, "cache") });
        await HttpCacheExtension.HookFor(options)!.ExecuteAsync(context, async given =>
        {
            await given.HeaderOutput!.WriteAsync("HTTP/1.1 200 OK\r\nCache-Control: private, max-age=600\r\n\r\n"u8.ToArray());
            await given.Output.WriteAsync(Encoding.ASCII.GetBytes(originPage));
            return TransferResult.Success(originPage.Length) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "private, max-age=600")] },
            };
        });
        return Encoding.ASCII.GetString(output.ToArray());
    }
}
