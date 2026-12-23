using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>A response reused without validation carries an <c>Age</c> field (RFC 9111 §4, §5.1).</summary>
[TestClass]
public sealed class ReusedResponseAgeTests
{
    private static readonly DateTimeOffset Noon = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Path.Combine(Path.GetTempPath(), "httpcache-age-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteDirectory()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_AReusedResponse_CarriesItsCurrentAge_Rfc9111Section4()
    {
        await StoreAsync("Cache-Control: max-age=600");
        var later = Context(Noon.AddSeconds(30.9));

        var result = await Hook().ExecuteAsync(later, NeverCalled);

        const string Head = "HTTP/1.1 200 OK\r\nCache-Control: max-age=600\r\nAge: 30\r\n\r\n";
        Assert.AreEqual(Head, Text(later.HeaderOutput!));
        Assert.AreEqual(Head.Length, result.Report!.HeaderSize);
        CollectionAssert.Contains(result.Report.ResponseHeaders.ToList(), new KeyValuePair<string, string>("Age", "30"));
    }

    [TestMethod]
    public async Task ExecuteAsync_AReusedResponseThatArrivedWithAnAge_CarriesOneAgeThatIncludesIt_Rfc9111Section5_1()
    {
        await StoreAsync("Age: 100", "Cache-Control: max-age=600", "age: 7");
        var later = Context(Noon.AddSeconds(30));

        await Hook().ExecuteAsync(later, NeverCalled);

        Assert.AreEqual("HTTP/1.1 200 OK\r\nCache-Control: max-age=600\r\nAge: 130\r\n\r\n", Text(later.HeaderOutput!));
    }

    [TestMethod]
    public async Task ExecuteAsync_AReusedResponseAfterTheClockWentBack_CarriesAgeZero_Rfc9111Section5_1()
    {
        await StoreAsync("Cache-Control: max-age=600");
        var earlier = Context(Noon.AddSeconds(-30));

        await Hook().ExecuteAsync(earlier, NeverCalled);

        StringAssert.Contains(Text(earlier.HeaderOutput!), "\r\nAge: 0\r\n");
    }

    [TestMethod]
    public async Task ExecuteAsync_AGatewayTimeoutTheCacheMakes_CarriesNoAge_Rfc9111Section5_2_1_7()
    {
        var context = Context(Noon, "Cache-Control: only-if-cached");

        await Hook().ExecuteAsync(context, NeverCalled);

        Assert.AreEqual("HTTP/1.1 504 Gateway Timeout\r\nContent-Length: 0\r\n\r\n", Text(context.HeaderOutput!));
    }

    private static ValueTask<TransferResult> NeverCalled(ITransferContext context) => throw new AssertFailedException("The origin was contacted.");

    private static string Text(Stream stream) => Encoding.Latin1.GetString(((MemoryStream)stream).ToArray());

    private static TransferContext Context(DateTimeOffset now, params string[] requestFields) => new()
    {
        Url = CurlUrl.Parse("http://example.com/r"),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
        Http = new HttpRequestOptions { Headers = requestFields },
        TimeProvider = new FixedTimeProvider(now),
    };

    private ITransferHook Hook() => HttpCacheExtension.HookFor(new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = _directory }))!;

    /// <summary>Stores a 200 response with <paramref name="fields" />, received at noon.</summary>
    private async Task StoreAsync(params string[] fields) =>
        await Hook().ExecuteAsync(Context(Noon), async context =>
        {
            await context.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\n\r\n"));
            return TransferResult.Success(0) with
            {
                Report = new TransferReport
                {
                    ResponseCode = 200,
                    ResponseHeaders = [.. fields.Select(field => field.Split(": ", 2)).Select(parts => new KeyValuePair<string, string>(parts[0], parts[1]))],
                },
            };
        });
}
