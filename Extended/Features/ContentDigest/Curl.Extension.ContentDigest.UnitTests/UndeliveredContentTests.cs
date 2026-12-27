using System.Security.Cryptography;
using System.Text;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.ContentDigest.UnitTests;

/// <summary>
/// Pins the fix for EXT-318 (ADR-2004): <c>--content-digest</c> does not judge content curl left out of the output, and
/// judges every other response's.
/// </summary>
[TestClass]
public sealed class UndeliveredContentTests
{
    private const string Mismatch = "Content-Digest sha-256 does not match the response body";

    private static readonly HttpRequestOptions Following = new() { FollowRedirects = true };

    [TestMethod]
    [DataRow(301)]
    [DataRow(302)]
    [DataRow(308)]
    public async Task ExecuteAsync_ARedirectThatIsFollowed_IsNotJudged(int code)
    {
        var result = await RunAsync(Context(Following), code, string.Empty, "http://example.com/t", ("Content-Digest", DigestOf("go there\n")));

        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    [DataRow(302, false, "http://example.com/t", DisplayName = "not followed without -L")]
    [DataRow(302, true, null, DisplayName = "no Location to follow")]
    [DataRow(201, true, "http://example.com/t", DisplayName = "a Location that is no redirect")]
    [DataRow(404, true, "http://example.com/t", DisplayName = "an error with a Location")]
    [DataRow(200, true, null, DisplayName = "the final response")]
    public async Task ExecuteAsync_AnyOtherResponseWithAWrongDigest_FailsWithExit56(int code, bool follows, string? redirectUrl)
    {
        var result = await RunAsync(Context(new HttpRequestOptions { FollowRedirects = follows }), code, "tampered", redirectUrl, ("Content-Digest", DigestOf("OK\n")));

        Assert.AreEqual((CurlExitCode.RecvError, Mismatch), (result.ExitCode, result.ErrorMessage));
    }

    [TestMethod]
    public async Task ExecuteAsync_A416ToAFinishedResume_IsNotJudged()
    {
        var result = await RunAsync(Context(resumeFrom: 3), 416, string.Empty, null, ("Content-Range", "bytes */3"), ("Content-Digest", DigestOf("an error")), ("Repr-Digest", DigestOf("an error")));

        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    public async Task ExecuteAsync_AWholeAnswerAsLongAsTheOffset_IsNotJudgedSinceCurlDoesNotReadIt()
    {
        var result = await RunAsync(Context(resumeFrom: 3), 200, string.Empty, null, ("Content-Length", "3"), ("Content-Digest", DigestOf("OK\n")));

        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    [DataRow(0L, 416, "", "Content-Length", "3", DisplayName = "416 without a resume")]
    [DataRow(3L, 206, "tampered", "Content-Range", "bytes 3-10/11", DisplayName = "a resumed part")]
    [DataRow(3L, 206, "", "Content-Range", "bytes 3-10/11", DisplayName = "an empty part")]
    [DataRow(3L, 200, "", "Content-Length", "0", DisplayName = "an empty whole answer")]
    [DataRow(3L, 200, "", "Server", "x", DisplayName = "an answer of no stated length")]
    [DataRow(3L, 200, "tam", "Content-Length", "3", DisplayName = "content that was delivered")]
    public async Task ExecuteAsync_AResumeAnsweredOtherwiseWithAWrongDigest_FailsWithExit56(long resumeFrom, int code, string body, string field, string value)
    {
        var result = await RunAsync(Context(resumeFrom: resumeFrom), code, body, null, (field, value), ("Content-Digest", DigestOf("OK\n")));

        Assert.AreEqual((CurlExitCode.RecvError, Mismatch), (result.ExitCode, result.ErrorMessage));
    }

    [TestMethod]
    public async Task ExecuteAsync_A416ToARequestWithABody_IsJudgedSinceItResumesNoDownload()
    {
        var posted = Context(new HttpRequestOptions { Body = new BytesBody("x"u8.ToArray(), "text/plain") }, resumeFrom: 3);
        var uploaded = Context(resumeFrom: 3, upload: new MemoryStream());

        Assert.AreEqual(CurlExitCode.RecvError, (await RunAsync(posted, 416, string.Empty, null, ("Content-Digest", DigestOf("OK\n")))).ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, (await RunAsync(uploaded, 416, string.Empty, null, ("Content-Digest", DigestOf("OK\n")))).ExitCode);
    }

    [TestMethod]
    [DataRow("bytes 0-7/8", CurlExitCode.RecvError)]
    [DataRow("Bytes 0-7/8", CurlExitCode.RecvError)]
    [DataRow("bytes 0-7/9", CurlExitCode.Ok)]
    [DataRow("bytes 1-8/9", CurlExitCode.Ok)]
    [DataRow("bytes 0-7/*", CurlExitCode.Ok)]
    [DataRow("bytes 0-x/8", CurlExitCode.Ok)]
    [DataRow("bytes 0-7", CurlExitCode.Ok)]
    [DataRow(null, CurlExitCode.Ok)]
    public async Task ExecuteAsync_AWrongReprDigestOnA206_FailsOnlyWhenTheRangeIsAllOfIt_Rfc9530Section3(string? contentRange, CurlExitCode expected)
    {
        (string, string)[] range = contentRange is null ? [] : [("Content-Range", contentRange)];

        var result = await RunAsync(Context(), 206, "tampered", null, [.. range, ("Repr-Digest", DigestOf("original"))]);

        Assert.AreEqual(expected, result.ExitCode);
    }

    private static string DigestOf(string body) => "sha-256=:" + Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(body))) + ":";

    private static TransferContext Context(HttpRequestOptions? http = null, long? resumeFrom = null, Stream? upload = null) => new()
    {
        Url = CurlUrl.Parse("http://example.com/r"),
        Output = new MemoryStream(),
        Http = http ?? new HttpRequestOptions(),
        ResumeFrom = resumeFrom,
        Upload = upload,
    };

    /// <summary>Runs the hook over a stand-in for curl's handler that writes <paramref name="written" /> and reports the response.</summary>
    private static async Task<TransferResult> RunAsync(TransferContext context, int code, string written, string? redirectUrl, params (string Name, string Value)[] fields) =>
        await new ContentDigestTransferHook().ExecuteAsync(context, async inner =>
        {
            await inner.Output.WriteAsync(Encoding.ASCII.GetBytes(written));
            return TransferResult.Success(written.Length) with
            {
                Report = new TransferReport
                {
                    ResponseCode = code,
                    RedirectUrl = redirectUrl,
                    ResponseHeaders = [.. fields.Select(field => new KeyValuePair<string, string>(field.Name, field.Value))],
                },
            };
        });
}
