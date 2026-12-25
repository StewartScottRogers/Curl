using System.Text;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Checksum.UnitTests;

/// <summary>
/// Fitness finding EXT-294 (BL-7186, ADR-1833): an HTTP error response is not the download, so <c>--checksum</c> fails it
/// with exit 22, the result <c>--retry</c> retries for a transient status, not with exit 61.
/// </summary>
[TestClass]
public sealed class FitnessExt294Tests
{
    // SHA-256 of "hello\n".
    private const string Sha256OfHelloLine = "sha256:5891b5b522d5df086d0ff0b110fbd9d21bb4fc7163af34d08286a2e846f6be03";

    [TestMethod]
    [DataRow(400)]
    [DataRow(404)]
    [DataRow(503)]
    public async Task ExecuteAsync_AnHttpErrorResponse_FailsWithExit22NamingTheStatusAndKeepingTheReport(int status)
    {
        var report = new TransferReport { ResponseCode = status };

        var result = await RunAsync("busy", report);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual($"The requested URL returned error: {status} (--checksum verifies no error response)", result.ErrorMessage);
        Assert.AreSame(report, result.Report);
    }

    [TestMethod]
    public async Task ExecuteAsync_AnErrorResponseWithTheExpectedDigest_Succeeds()
    {
        var result = await RunAsync("hello\n", new TransferReport { ResponseCode = 404 });

        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    public async Task ExecuteAsync_AnotherBodyUnderASuccessStatus_StillFailsWithExit61()
    {
        var result = await RunAsync("busy", new TransferReport { ResponseCode = 200 });

        Assert.AreEqual(CurlExitCode.BadContentEncoding, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_AnFtp4xxReplyOnASuccessfulTransfer_StillFailsWithExit61()
    {
        var result = await RunAsync("busy", new TransferReport { ResponseCode = 426 }, "ftp://example.com/f");

        Assert.AreEqual(CurlExitCode.BadContentEncoding, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_AnErrorStatusFromTheHttpUrlAnFtpUrlEndedAt_FailsWithExit22()
    {
        var result = await RunAsync("busy", new TransferReport { ResponseCode = 503, EffectiveUrl = "http://example.com/f" }, "ftp://example.com/f");

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
    }

    private static async Task<TransferResult> RunAsync(string body, TransferReport report, string url = "http://example.com/f")
    {
        var hook = new ChecksumTransferHook(ExpectedChecksum.TryParse(Sha256OfHelloLine)!);
        var context = new TransferContext { Url = CurlUrl.Parse(url), Output = new MemoryStream() };

        return await hook.ExecuteAsync(context, async inner =>
        {
            await inner.Output.WriteAsync(Encoding.ASCII.GetBytes(body));
            return TransferResult.Success(body.Length) with { Report = report };
        });
    }
}
