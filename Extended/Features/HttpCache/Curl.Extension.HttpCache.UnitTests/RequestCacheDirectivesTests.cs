using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Pins what a request's own cache directives do under <c>--cache-dir</c> (BL-7078, ADR-1763): <c>max-stale</c> and
/// <c>min-fresh</c> (RFC 9111 §5.2.1.2, §5.2.1.3), <c>only-if-cached</c> (§5.2.1.7) and <c>Pragma: no-cache</c> (§5.4).
/// </summary>
[TestClass]
public sealed class RequestCacheDirectivesTests
{
    private const string GatewayTimeoutHead = "HTTP/1.1 504 Gateway Timeout\r\nContent-Length: 0\r\n\r\n";

    private static readonly DateTimeOffset Noon = new(2026, 10, 29, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Path.Combine(Path.GetTempPath(), "httpcache-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteDirectory()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    [DataRow("max-stale=40", 90, false, DisplayName = "stale by 30 s, 40 accepted")]
    [DataRow("max-stale=30", 90, false, DisplayName = "stale by exactly the value")]
    [DataRow("max-stale=20", 90, true, DisplayName = "stale by more than the value")]
    [DataRow("max-stale", 90000, false, DisplayName = "no value accepts any staleness")]
    [DataRow("max-stale=soon", 90, true, DisplayName = "a value that is not delta-seconds accepts none")]
    [DataRow("max-stale=40, max-age=80", 90, true, DisplayName = "max-age still limits the age")]
    [DataRow("min-fresh=20", 30, false, DisplayName = "fresh for 30 s more, 20 asked")]
    [DataRow("min-fresh=40", 30, true, DisplayName = "fresh for 30 s more, 40 asked")]
    [DataRow("min-fresh=0, max-stale", 90, true, DisplayName = "min-fresh refuses a stale response")]
    public async Task ExecuteAsync_ARequestDirective_DecidesWhetherTheStoredResponseIsReused(string directives, int secondsLater, bool contactsTheOrigin)
    {
        await StoreAsync("Cache-Control: max-age=60");

        var (contacted, context, _) = await RunAsync(secondsLater, "Cache-Control: " + directives);

        Assert.AreEqual(contactsTheOrigin, contacted);
        Assert.AreEqual(contactsTheOrigin ? "new body" : "stored body", Text(context.Output));
    }

    [TestMethod]
    [DataRow("Cache-Control: max-age=60, must-revalidate")]
    [DataRow("Cache-Control: max-age=600, no-cache")]
    public async Task ExecuteAsync_MaxStaleWhereTheResponseForbidsStaleUse_ContactsTheOrigin(string responseField)
    {
        await StoreAsync(responseField);

        var (contacted, _, _) = await RunAsync(90, "Cache-Control: max-stale");

        Assert.IsTrue(contacted);
    }

    [TestMethod]
    public async Task ExecuteAsync_OnlyIfCachedWithNothingStored_AnswersA504WithoutContactingTheOrigin()
    {
        var (contacted, context, result) = await RunAsync(0, "Cache-Control: only-if-cached");

        Assert.IsFalse(contacted);
        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(GatewayTimeoutHead, Text(context.HeaderOutput!));
        Assert.AreEqual(string.Empty, Text(context.Output));
        Assert.AreEqual(504, result.Report!.ResponseCode);
        Assert.AreEqual(GatewayTimeoutHead.Length, result.Report.HeaderSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_OnlyIfCachedWithNothingStoredUnderFail_ExitsWith22()
    {
        var (contacted, _, result) = await RunAsync(0, "Cache-Control: only-if-cached", HttpFailMode.Fail);

        Assert.IsFalse(contacted);
        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 504", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("only-if-cached", 30, 200, "stored body", DisplayName = "fresh")]
    [DataRow("only-if-cached", 90, 504, "", DisplayName = "stale")]
    [DataRow("only-if-cached, max-stale", 90, 200, "stored body", DisplayName = "stale but accepted")]
    [DataRow("only-if-cached, no-cache", 30, 504, "", DisplayName = "no-cache refuses reuse")]
    public async Task ExecuteAsync_OnlyIfCachedWithAStoredResponse_NeverContactsTheOrigin(string directives, int secondsLater, int status, string body)
    {
        await StoreAsync("Cache-Control: max-age=60");

        var (contacted, context, result) = await RunAsync(secondsLater, "Cache-Control: " + directives);

        Assert.IsFalse(contacted);
        Assert.AreEqual(status, result.Report!.ResponseCode);
        Assert.AreEqual(body, Text(context.Output));
    }

    [TestMethod]
    [DataRow(new[] { "Pragma: no-cache" }, true, DisplayName = "alone")]
    [DataRow(new[] { "pragma: token, No-Cache" }, true, DisplayName = "in a list, any case")]
    [DataRow(new[] { "Pragma: other" }, false, DisplayName = "another pragma")]
    [DataRow(new[] { "Pragma: no-cache", "Cache-Control: max-age=600" }, false, DisplayName = "Cache-Control takes its place")]
    public async Task ExecuteAsync_PragmaNoCache_RevalidatesOnlyWithoutACacheControlField(string[] requestFields, bool contactsTheOrigin)
    {
        await StoreAsync("Cache-Control: max-age=60");

        var (contacted, _, _) = await RunAsync(30, requestFields);

        Assert.AreEqual(contactsTheOrigin, contacted);
    }

    private static string Text(Stream stream) => Encoding.Latin1.GetString(((MemoryStream)stream).ToArray());

    private static TransferContext Context(int secondsLater, HttpFailMode fail, string[] requestFields) => new()
    {
        Url = CurlUrl.Parse("http://example.com/r"),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
        Http = new HttpRequestOptions { Headers = requestFields, Fail = fail },
        TimeProvider = new FixedTimeProvider(Noon.AddSeconds(secondsLater)),
    };

    private static async ValueTask<TransferResult> AnswerAsync(ITransferContext context, string responseField, string body)
    {
        await context.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\n" + responseField + "\r\n\r\n"));
        await context.Output.WriteAsync(Encoding.Latin1.GetBytes(body));
        var parts = responseField.Split(':', 2);
        return TransferResult.Success(body.Length) with
        {
            Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new(parts[0], parts[1].Trim())] },
        };
    }

    private ITransferHook Hook() => HttpCacheExtension.HookFor(new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = _directory }))!;

    private async Task StoreAsync(string responseField) =>
        await Hook().ExecuteAsync(Context(0, HttpFailMode.None, []), context => AnswerAsync(context, responseField, "stored body"));

    private Task<(bool Contacted, TransferContext Context, TransferResult Result)> RunAsync(int secondsLater, string requestField, HttpFailMode fail = HttpFailMode.None) =>
        RunAsync(secondsLater, [requestField], fail);

    private async Task<(bool Contacted, TransferContext Context, TransferResult Result)> RunAsync(int secondsLater, string[] requestFields, HttpFailMode fail = HttpFailMode.None)
    {
        var context = Context(secondsLater, fail, requestFields);
        var contacted = false;
        var result = await Hook().ExecuteAsync(context, sent =>
        {
            contacted = true;
            return AnswerAsync(sent, "Cache-Control: max-age=60", "new body");
        });
        return (contacted, context, result);
    }
}
