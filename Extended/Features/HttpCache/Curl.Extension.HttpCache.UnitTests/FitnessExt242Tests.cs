using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-242 (BL-7024, ADR-1740): an answer from the directory applies <c>-f</c>,
/// <c>--fail-with-body</c> and <c>--max-filesize</c> as the fetched response would, and a status
/// <c>--retry</c> retries is not stored.
/// </summary>
[TestClass]
public sealed class FitnessExt242Tests
{
    private const string Head404 = "HTTP/1.1 404 X\r\nCache-Control: max-age=600\r\n\r\n";

    private static readonly DateTimeOffset Noon = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext242-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public async Task ExecuteAsync_AStored404UnderFail_IsExit22WithTheHeadAndNoBody()
    {
        await RunAsync(404, "0123456789");

        var (context, result, fetched) = await RunAsync(404, "0123456789", HttpFailMode.Fail);

        Assert.IsFalse(fetched);
        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 404", result.ErrorMessage);
        Assert.AreEqual(404, result.Report!.ResponseCode);
        Assert.AreEqual(0, result.Report.DownloadSize);
        Assert.AreEqual(Head404.Replace("\r\n\r\n", "\r\nAge: 0\r\n\r\n", StringComparison.Ordinal), Text(context.HeaderOutput!));
        Assert.AreEqual(string.Empty, Text(context.Output));
    }

    [TestMethod]
    public async Task ExecuteAsync_AStored404UnderFailWithBody_WritesTheBodyThenExit22()
    {
        await RunAsync(404, "0123456789");

        var (context, result, fetched) = await RunAsync(404, "0123456789", HttpFailMode.FailWithBody);

        Assert.IsFalse(fetched);
        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("HTTP response code said error", result.WriteOutErrorMessage);
        Assert.AreEqual(10, result.BytesTransferred);
        Assert.AreEqual(10, result.Report!.DownloadSize);
        Assert.AreEqual("0123456789", Text(context.Output));
    }

    [TestMethod]
    [DataRow(HttpFailMode.Fail)]
    [DataRow(HttpFailMode.FailWithBody)]
    public async Task ExecuteAsync_AStored200UnderFail_Succeeds(HttpFailMode fail)
    {
        await RunAsync(200, "0123456789");

        var (context, result, fetched) = await RunAsync(200, "0123456789", fail);

        Assert.IsFalse(fetched);
        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("0123456789", Text(context.Output));
    }

    [TestMethod]
    public async Task ExecuteAsync_AStoredContentLengthOverMaxFileSize_IsExit63WithNoBody()
    {
        await RunAsync(200, "0123456789", responseFields: "Content-Length: 10");

        var (context, result, fetched) = await RunAsync(200, "0123456789", maxFileSize: 5);

        Assert.IsFalse(fetched);
        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
        Assert.AreEqual("Maximum file size exceeded", result.ErrorMessage);
        Assert.AreEqual(string.Empty, Text(context.Output));
    }

    [TestMethod]
    public async Task ExecuteAsync_AStoredBodyWithoutContentLengthOverMaxFileSize_WritesUpToTheLimitThenExit63()
    {
        await RunAsync(200, "0123456789");

        var (context, result, _) = await RunAsync(200, "0123456789", maxFileSize: 5);

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
        Assert.AreEqual("Exceeded the maximum allowed file size (5) with 5 bytes", result.ErrorMessage);
        Assert.AreEqual(5, result.Report!.DownloadSize);
        Assert.AreEqual("01234", Text(context.Output));
    }

    [TestMethod]
    [DataRow(0L)]
    [DataRow(10L)]
    public async Task ExecuteAsync_AStoredBodyWithinMaxFileSize_IsWrittenWhole(long maxFileSize)
    {
        await RunAsync(200, "0123456789", responseFields: "Content-Length: 10");

        var (context, result, _) = await RunAsync(200, "0123456789", maxFileSize: maxFileSize);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("0123456789", Text(context.Output));
    }

    [TestMethod]
    public async Task ExecuteAsync_A304UpdatingAStored404UnderFail_IsExit22()
    {
        await RunAsync(404, "0123456789", responseFields: "ETag: \"v1\"");

        var (context, result, fetched) = await RunAsync(304, string.Empty, HttpFailMode.Fail, requestField: "Cache-Control: no-cache");

        Assert.IsTrue(fetched);
        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual(404, result.Report!.ResponseCode);
        Assert.AreEqual(string.Empty, Text(context.Output));
    }

    [TestMethod]
    [DataRow(408)]
    [DataRow(429)]
    [DataRow(500)]
    [DataRow(502)]
    [DataRow(503)]
    [DataRow(504)]
    [DataRow(522)]
    [DataRow(524)]
    public async Task ExecuteAsync_AStatusRetryRetries_IsNotStored(int status)
    {
        await RunAsync(status, "busy");

        var (context, _, fetched) = await RunAsync(200, "ready");

        Assert.IsTrue(fetched);
        Assert.AreEqual("ready", Text(context.Output));
    }

    private static string Text(Stream stream) => Encoding.Latin1.GetString(((MemoryStream)stream).ToArray());

    // Answers as curl's handler would when the request goes out; Fetched says whether it did.
    private async Task<(TransferContext Context, TransferResult Result, bool Fetched)> RunAsync(
        int status, string body, HttpFailMode fail = HttpFailMode.None, long? maxFileSize = null, string? requestField = null, string? responseFields = null)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:27011/x"),
            Output = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            MaxFileSize = maxFileSize,
            Http = new HttpRequestOptions { Fail = fail, Headers = requestField is null ? [] : [requestField] },
            TimeProvider = new FixedTimeProvider(Noon),
        };
        var fetched = false;
        var hook = HttpCacheExtension.HookFor(new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = _directory }))!;
        var result = await hook.ExecuteAsync(context, async given =>
        {
            fetched = true;
            string[] fields = responseFields is null ? ["Cache-Control: max-age=600"] : ["Cache-Control: max-age=600", responseFields];
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes($"HTTP/1.1 {status} X\r\n{string.Join("\r\n", fields)}\r\n\r\n"));
            await given.Output.WriteAsync(Encoding.Latin1.GetBytes(body));
            return TransferResult.Success(body.Length) with
            {
                Report = new TransferReport
                {
                    ResponseCode = status,
                    ResponseHeaders = [.. fields.Select(field => field.Split(": ", 2)).Select(parts => new KeyValuePair<string, string>(parts[0], parts[1]))],
                },
            };
        });
        return (context, result, fetched);
    }
}
