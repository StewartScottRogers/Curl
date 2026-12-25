using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-290 (BL-7183, ADR-1871): a 304 that the cache's own condition caused and that does not select the
/// stored response never reaches a user who asked for no condition; the request goes again without the condition.
/// </summary>
[TestClass]
public sealed class FitnessExt290Tests
{
    private const string LastModified = "Last-Modified: Thu, 02 Jan 2025 00:00:00 GMT";

    private const string OlderLastModified = "Last-Modified: Mon, 01 Jan 2024 00:00:00 GMT";

    private static readonly DateTimeOffset Noon = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext290-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow(LastModified, OlderLastModified, DisplayName = "Last-Modified rolled back")]
    [DataRow("ETag: \"a\"", "ETag: \"b\"", DisplayName = "another ETag")]
    [DataRow("ETag: W/\"a\"", OlderLastModified, DisplayName = "weak ETag stored, another Last-Modified")]
    public async Task ExecuteAsync_A304ThatDoesNotSelectTheStoredResponse_SendsTheRequestAgainWithoutConditions_Rfc9111Section4_3_3(string stored, string answered)
    {
        await RunAsync(Noon, [], "0123456789", stored, answered);

        var (context, result, sent) = await RunAsync(Noon.AddSeconds(1), ["Cache-Control: no-cache"], "current!!!", stored, answered);

        Assert.HasCount(2, sent);
        CollectionAssert.AreEqual(new[] { "Cache-Control: no-cache" }, sent[1].Http!.Headers.ToArray());
        Assert.AreEqual(200, result.Report!.ResponseCode);
        Assert.AreEqual(10, result.BytesTransferred);
        Assert.AreEqual("current!!!", Text(context.Output));
        Assert.AreEqual($"HTTP/1.1 200 X\r\n{stored}\r\n\r\n", Text(context.HeaderOutput!));
        Assert.AreEqual($"HTTP/1.1 200 X\r\n{stored}\r\n\r\n", Text(context.DumpHeaderOutput!));
    }

    [TestMethod]
    public async Task ExecuteAsync_TheResponseToTheRequestSentAgain_ReplacesTheStoredOne()
    {
        await RunAsync(Noon, [], "0123456789", LastModified, OlderLastModified);
        await RunAsync(Noon.AddSeconds(1), ["Cache-Control: no-cache"], "current!!!", LastModified, OlderLastModified);

        var (context, _, sent) = await RunAsync(Noon.AddSeconds(2), ["Cache-Control: only-if-cached, max-stale"], "unused", LastModified, OlderLastModified);

        Assert.HasCount(0, sent);
        Assert.AreEqual("current!!!", Text(context.Output));
    }

    private static string Text(Stream stream) => Encoding.Latin1.GetString(((MemoryStream)stream).ToArray());

    /// <summary>
    /// Runs one transfer against an origin that answers a conditional request 304 with <paramref name="notModified"/>
    /// and any other with 200, <paramref name="page"/> and <paramref name="validator"/>.
    /// </summary>
    private async Task<(TransferContext Context, TransferResult Result, List<ITransferContext> Sent)> RunAsync(
        DateTimeOffset now, string[] requestFields, string page, string validator, string notModified)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:27011/f"),
            Output = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            DumpHeaderOutput = new MemoryStream(),
            Http = new HttpRequestOptions { Headers = requestFields },
            TimeProvider = new FixedTimeProvider(now),
        };
        List<ITransferContext> sent = [];
        var hook = HttpCacheExtension.HookFor(new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = _directory }))!;
        var result = await hook.ExecuteAsync(context, async given =>
        {
            sent.Add(given);
            var conditional = given.Http!.Headers.Any(line => line.StartsWith("If-", StringComparison.Ordinal));
            var (code, field, body) = conditional ? (304, notModified, string.Empty) : (200, validator, page);
            var head = Encoding.Latin1.GetBytes($"HTTP/1.1 {code} X\r\n{field}\r\n\r\n");
            await given.HeaderOutput!.WriteAsync(head);
            if (given.DumpHeaderOutput is { } dump)
            {
                await dump.WriteAsync(head);
            }

            await given.Output.WriteAsync(Encoding.Latin1.GetBytes(body));
            var parts = field.Split(": ", 2);
            return TransferResult.Success(body.Length) with
            {
                Report = new TransferReport { ResponseCode = code, ResponseHeaders = [new(parts[0], parts[1])] },
            };
        });
        return (context, result, sent);
    }
}
