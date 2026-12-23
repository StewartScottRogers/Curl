using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-232 (BL-6985, ADR-1683): a 304 that repeats no validator answers a revalidation with the stored
/// response, not with an empty 304; a 304 that may be answering the request's own condition is still passed on.
/// </summary>
[TestClass]
public sealed class FitnessExt232Tests
{
    private const string LastModified = "Last-Modified: Wed, 28 Oct 2026 12:00:00 GMT";

    private static readonly DateTimeOffset Noon = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext232-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    [DataRow(LastModified, "Cache-Control: no-cache", DisplayName = "Last-Modified entry, no-cache")]
    [DataRow(LastModified, "Cache-Control: max-age=0", DisplayName = "Last-Modified entry, max-age=0")]
    [DataRow("ETag: \"v1\"", "Cache-Control: no-cache", DisplayName = "ETag entry, no-cache")]
    [DataRow("ETag: \"v1\"", "Cache-Control: max-age=0", DisplayName = "ETag entry, max-age=0")]
    public async Task ExecuteAsync_A304WithNoValidator_IsAnsweredWithTheStoredResponse_Rfc9110Section15_4_5(string validator, string requestField)
    {
        await RunAsync(Noon, [], 200, "0123456789", validator);

        for (var run = 1; run <= 2; run++)
        {
            var (context, result, sent) = await RunAsync(Noon.AddSeconds(run), [requestField], 304, string.Empty, "Server: s");

            Assert.IsNotNull(sent, "the request revalidates");
            Assert.AreEqual(200, result.Report!.ResponseCode);
            Assert.AreEqual(10, result.Report.DownloadSize);
            Assert.AreEqual("0123456789", Text(context.Output));
        }
    }

    [TestMethod]
    [DataRow("ETag: \"v1\"", "ETag: \"v2\"")]
    [DataRow(LastModified, "Last-Modified: Thu, 29 Oct 2026 12:00:00 GMT")]
    public async Task ExecuteAsync_A304WhoseValidatorContradictsTheStoredOne_IsWrittenAsReceived_Rfc9111Section4_3_4(string stored, string answered)
    {
        await RunAsync(Noon, [], 200, "0123456789", stored);

        var (context, result, _) = await RunAsync(Noon.AddSeconds(1), ["Cache-Control: no-cache"], 304, string.Empty, answered);

        Assert.AreEqual(304, result.Report!.ResponseCode);
        Assert.AreEqual(string.Empty, Text(context.Output));
    }

    [TestMethod]
    [DataRow("If-None-Match: \"mine\"")]
    [DataRow("if-modified-since: Thu, 29 Oct 2026 12:00:00 GMT")]
    public async Task ExecuteAsync_A304WithNoValidatorToARequestWithItsOwnCondition_IsWrittenAsReceived(string condition)
    {
        await RunAsync(Noon, [condition], 200, "0123456789", "ETag: \"v1\"");

        var (context, result, _) = await RunAsync(Noon.AddSeconds(1), [condition], 304, string.Empty, "Server: s");

        Assert.AreEqual(304, result.Report!.ResponseCode);
        Assert.AreEqual(string.Empty, Text(context.Output));
    }

    [TestMethod]
    [DataRow("Cache-Control: max-age=0", 1, true, DisplayName = "max-age=0")]
    [DataRow("Cache-Control: max-age=0", 0, true, DisplayName = "max-age=0 at age zero")]
    [DataRow("Cache-Control: max-age=10", 11, true, DisplayName = "older than max-age")]
    [DataRow("Cache-Control: max-age=10", 10, false, DisplayName = "no older than max-age")]
    [DataRow("Cache-Control: max-age=soon", 11, false, DisplayName = "max-age that is not delta-seconds")]
    public async Task ExecuteAsync_ARequestWithMaxAge_RevalidatesAFreshStoredResponseOlderThanIt_Rfc9111Section5_2_1_1(string requestField, int age, bool revalidates)
    {
        await RunAsync(Noon, [], 200, "0123456789", "ETag: \"v1\"", "Cache-Control: max-age=600");

        var (context, _, sent) = await RunAsync(Noon.AddSeconds(age), [requestField], 304, string.Empty, "Server: s");

        Assert.AreEqual(revalidates, sent is not null);
        Assert.AreEqual("0123456789", Text(context.Output));
    }

    private static string Text(Stream stream) => Encoding.Latin1.GetString(((MemoryStream)stream).ToArray());

    private async Task<(TransferContext Context, TransferResult Result, ITransferContext? Sent)> RunAsync(
        DateTimeOffset now, string[] requestFields, int code, string body, params string[] responseFields)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:27011/f.txt"),
            Output = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            Http = new HttpRequestOptions { Headers = requestFields },
            TimeProvider = new FixedTimeProvider(now),
        };
        ITransferContext? sent = null;
        var hook = HttpCacheExtension.HookFor(new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = _directory }))!;
        var result = await hook.ExecuteAsync(context, async given =>
        {
            sent = given;
            var head = $"HTTP/1.1 {code} X\r\n" + string.Concat(responseFields.Select(field => field + "\r\n")) + "\r\n";
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes(head));
            await given.Output.WriteAsync(Encoding.Latin1.GetBytes(body));
            return TransferResult.Success(body.Length) with
            {
                Report = new TransferReport
                {
                    ResponseCode = code,
                    ResponseHeaders = [.. responseFields.Select(field => field.Split(": ", 2)).Select(parts => new KeyValuePair<string, string>(parts[0], parts[1]))],
                },
            };
        });
        return (context, result, sent);
    }
}
