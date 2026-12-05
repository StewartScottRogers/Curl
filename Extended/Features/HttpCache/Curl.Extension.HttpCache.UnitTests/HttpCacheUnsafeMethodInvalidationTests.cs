using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>RFC 9111 §4.4: a non-error response to an unsafe method invalidates the stored responses it names (BL-6382, EXT-146).</summary>
[TestClass]
public sealed class HttpCacheUnsafeMethodInvalidationTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Path.Combine(Path.GetTempPath(), "httpcache-inv-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteDirectory()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("PUT", DisplayName = "PUT")]
    [DataRow("DELETE", DisplayName = "DELETE")]
    [DataRow("PATCH", DisplayName = "PATCH")]
    [DataRow("POST", DisplayName = "POST by -X")]
    public async Task ExecuteAsync_AnUnsafeMethodThatSucceeds_RemovesTheStoredGet_Rfc9111Section4_4(string method)
    {
        await StoreGetAsync("http://example.com/p");

        await SendAsync(Context("http://example.com/p", new HttpRequestOptions { CustomMethod = method }), Answer(200));

        Assert.IsTrue(await ReachesOriginAsync("http://example.com/p"));
    }

    [TestMethod]
    public async Task ExecuteAsync_APostWithData_RemovesTheStoredGet_Rfc9111Section4_4()
    {
        await StoreGetAsync("http://example.com/p");
        var post = Context("http://example.com/p", new HttpRequestOptions(), postData: new byte[] { 1 });

        var result = await SendAsync(post, Answer(201));

        Assert.AreEqual(201, result.Report!.ResponseCode);
        Assert.IsTrue(await ReachesOriginAsync("http://example.com/p"));
    }

    [TestMethod]
    public async Task ExecuteAsync_APostBody_AnEmptyPostAndAnUpload_EachRemoveTheStoredGet_Rfc9111Section4_4()
    {
        var bodies = new Func<TransferContext>[]
        {
            () => Context("http://example.com/p", new HttpRequestOptions { Body = new BytesBody(new byte[] { 1 }, "text/plain") }),
            () => Context("http://example.com/p", new HttpRequestOptions(), postWithoutData: true),
            () => Context("http://example.com/p", new HttpRequestOptions(), upload: new MemoryStream()),
        };

        foreach (var body in bodies)
        {
            await StoreGetAsync("http://example.com/p");

            await SendAsync(body(), Answer(204));

            Assert.IsTrue(await ReachesOriginAsync("http://example.com/p"));
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_ARedirectStatusToAnUnsafeMethod_AlsoRemovesTheStoredGet()
    {
        await StoreGetAsync("http://example.com/p");

        await SendAsync(Context("http://example.com/p", new HttpRequestOptions { CustomMethod = "DELETE" }), Answer(303));

        Assert.IsTrue(await ReachesOriginAsync("http://example.com/p"));
    }

    [TestMethod]
    [DataRow(400)]
    [DataRow(404)]
    [DataRow(500)]
    public async Task ExecuteAsync_AnUnsafeMethodThatGetsAnErrorStatus_KeepsTheStoredGet_Rfc9111Section4_4(int status)
    {
        await StoreGetAsync("http://example.com/p");

        await SendAsync(Context("http://example.com/p", new HttpRequestOptions { CustomMethod = "DELETE" }), Answer(status));

        Assert.IsFalse(await ReachesOriginAsync("http://example.com/p"));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnUnsafeMethodThatFailsWithoutAResponse_KeepsTheStoredGet()
    {
        await StoreGetAsync("http://example.com/p");

        await SendAsync(
            Context("http://example.com/p", new HttpRequestOptions { CustomMethod = "DELETE" }),
            _ => ValueTask.FromResult(TransferResult.Failure(CurlExitCode.CouldntConnect, "refused")));

        Assert.IsFalse(await ReachesOriginAsync("http://example.com/p"));
    }

    [TestMethod]
    [DataRow("OPTIONS")]
    [DataRow("TRACE")]
    [DataRow("HEAD")]
    [DataRow("GET")]
    public async Task ExecuteAsync_ASafeMethod_KeepsTheStoredGet(string method)
    {
        await StoreGetAsync("http://example.com/p");

        await SendAsync(Context("http://example.com/p", new HttpRequestOptions { CustomMethod = method }), Answer(200));

        Assert.IsFalse(await ReachesOriginAsync("http://example.com/p"));
    }

    [TestMethod]
    public async Task ExecuteAsync_AHeadRequestFromTheNoBodyOption_KeepsTheStoredGet()
    {
        await StoreGetAsync("http://example.com/p");

        await SendAsync(Context("http://example.com/p", new HttpRequestOptions(), noBody: true), Answer(200));

        Assert.IsFalse(await ReachesOriginAsync("http://example.com/p"));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnUnsafeMethodForAnotherUri_KeepsTheStoredGet()
    {
        await StoreGetAsync("http://example.com/p");
        await StoreGetAsync("http://example.com/q");

        await SendAsync(Context("http://example.com/q", new HttpRequestOptions { CustomMethod = "DELETE" }), Answer(200));

        Assert.IsFalse(await ReachesOriginAsync("http://example.com/p"));
        Assert.IsTrue(await ReachesOriginAsync("http://example.com/q"));
    }

    [TestMethod]
    public async Task ExecuteAsync_ALocationAndContentLocationOnTheSameOrigin_AreRemovedToo_Rfc9111Section4_4()
    {
        await StoreGetAsync("http://example.com/p");
        await StoreGetAsync("http://example.com/created");
        await StoreGetAsync("http://example.com/content");

        await SendAsync(
            Context("http://example.com/p", new HttpRequestOptions { CustomMethod = "POST" }),
            Answer(201, "Location: /created", "Content-Location: http://example.com/content#frag"));

        Assert.IsTrue(await ReachesOriginAsync("http://example.com/created"));
        Assert.IsTrue(await ReachesOriginAsync("http://example.com/content"));
    }

    [TestMethod]
    public async Task ExecuteAsync_ALocationOnAnotherOriginOrNoneParsable_IsNotRemoved_Rfc9111Section4_4()
    {
        await StoreGetAsync("http://other.example/created");
        await StoreGetAsync("https://example.com/created");
        await StoreGetAsync("http://example.com:8080/created");

        await SendAsync(
            Context("http://example.com/p", new HttpRequestOptions { CustomMethod = "POST" }),
            Answer(201, "Location: http://other.example/created", "Content-Location: https://example.com/created"));
        await SendAsync(
            Context("http://example.com/p", new HttpRequestOptions { CustomMethod = "POST" }),
            Answer(201, "Location: http://example.com:8080/created", "Content-Location: http://[bad"));

        Assert.IsFalse(await ReachesOriginAsync("http://other.example/created"));
        Assert.IsFalse(await ReachesOriginAsync("https://example.com/created"));
        Assert.IsFalse(await ReachesOriginAsync("http://example.com:8080/created"));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnUnsafeMethodOnATransferThatIsNotHttp_RunsUnchanged()
    {
        var context = Context("ftp://example.com/p", null);
        ITransferContext? sent = null;

        await SendAsync(context, given =>
        {
            sent = given;
            return ValueTask.FromResult(TransferResult.Success(0));
        });

        Assert.AreSame(context, sent);
        Assert.IsFalse(Directory.Exists(_directory));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnUnsafeMethodWithNothingStored_LeavesNoDirectory()
    {
        await SendAsync(Context("http://example.com/p", new HttpRequestOptions { CustomMethod = "DELETE" }), Answer(200));

        Assert.IsFalse(Directory.Exists(_directory));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnEntryThatCannotBeRemoved_LeavesTheTransferAsItWas()
    {
        await StoreGetAsync("http://example.com/p");
        var entry = Directory.EnumerateFiles(_directory, "*.entry").Single();
        using var locked = new FileStream(entry, FileMode.Open, FileAccess.Read, FileShare.None);

        var result = await SendAsync(Context("http://example.com/p", new HttpRequestOptions { CustomMethod = "DELETE" }), Answer(200));

        Assert.IsTrue(result.IsSuccess);
    }

    private static Func<ITransferContext, ValueTask<TransferResult>> Answer(int status, params string[] fields) => context =>
        ValueTask.FromResult(TransferResult.Success(0) with
        {
            Report = new TransferReport
            {
                ResponseCode = status,
                ResponseHeaders = [.. fields.Select(field => field.Split(": ", 2)).Select(parts => new KeyValuePair<string, string>(parts[0], parts[1]))],
            },
        });

    private ITransferHook Hook() => HttpCacheExtension.HookFor(new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = _directory }))!;

    private async Task<TransferResult> SendAsync(TransferContext context, Func<ITransferContext, ValueTask<TransferResult>> origin) =>
        await Hook().ExecuteAsync(context, origin);

    private async Task StoreGetAsync(string url)
    {
        await Hook().ExecuteAsync(Context(url, new HttpRequestOptions()), async context =>
        {
            await context.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: max-age=600\r\n\r\n"));
            await context.Output.WriteAsync(Encoding.Latin1.GetBytes("stored"));
            return TransferResult.Success(6) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=600")] },
            };
        });
    }

    /// <summary>True when a later GET of <paramref name="url"/> was not answered from the cache.</summary>
    private async Task<bool> ReachesOriginAsync(string url)
    {
        var reached = false;
        await Hook().ExecuteAsync(Context(url, new HttpRequestOptions(), secondsLater: 1), context =>
        {
            reached = true;
            return ValueTask.FromResult(TransferResult.Success(0));
        });
        return reached;
    }

    private static TransferContext Context(
        string url,
        HttpRequestOptions? http,
        ReadOnlyMemory<byte>? postData = null,
        bool postWithoutData = false,
        Stream? upload = null,
        bool noBody = false,
        int secondsLater = 0) => new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            DumpHeaderOutput = new MemoryStream(),
            Http = http,
            PostData = postData,
            PostWithoutData = postWithoutData,
            Upload = upload,
            NoBody = noBody,
            TimeProvider = new FixedTimeProvider(Noon.AddSeconds(secondsLater)),
        };
}
