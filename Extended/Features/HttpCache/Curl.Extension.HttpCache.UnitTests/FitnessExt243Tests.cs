using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-243 (BL-7025, ADR-1741): a response stored under one way of decoding the body does not answer a
/// request that decodes it another way.
/// </summary>
[TestClass]
public sealed class FitnessExt243Tests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext243-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow("--compressed")]
    [DataRow("--tr-encoding")]
    [DataRow("--raw content")]
    [DataRow("--raw transfer")]
    public async Task ExecuteAsync_ADecodingOption_IsNotAnsweredWithTheResponseStoredWithoutIt_NorTheReverse(string option)
    {
        Assert.AreEqual("plain", (await RunAsync(new(), "plain")).Output);
        Assert.AreEqual("other", (await RunAsync(Options(option), "other")).Output);

        var withOption = await RunAsync(Options(option), "unused");
        var without = await RunAsync(new(), "unused");

        Assert.IsFalse(withOption.Fetched);
        Assert.AreEqual("other", withOption.Output);
        Assert.IsFalse(without.Fetched);
        Assert.AreEqual("plain", without.Output);
    }

    private static HttpRequestOptions Options(string option) => option switch
    {
        "--compressed" => new() { Compressed = true },
        "--tr-encoding" => new() { TransferEncoding = true },
        "--raw content" => new() { PassesContentCoding = true },
        _ => new() { PassesTransferCoding = true },
    };

    private async Task<(string Output, bool Fetched)> RunAsync(HttpRequestOptions http, string body)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:27011/x"),
            Output = new MemoryStream(),
            Http = http,
            TimeProvider = new FixedTimeProvider(Noon),
        };
        var fetched = false;
        var hook = HttpCacheExtension.HookFor(new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = _directory }))!;
        await hook.ExecuteAsync(context, async given =>
        {
            fetched = true;
            await given.Output.WriteAsync(Encoding.Latin1.GetBytes(body));
            return TransferResult.Success(body.Length) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=600")] },
            };
        });
        return (Encoding.Latin1.GetString(((MemoryStream)context.Output).ToArray()), fetched);
    }
}
