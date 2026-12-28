using Curl.Protocol.Abstractions;

namespace Curl.Extension.ObliviousHttp.Relay;

/// <summary>BL-7481: -L and -c are refused before anything is sent, and -w gets the sizes, the version and the redirect URL.</summary>
[TestClass]
public sealed class FitnessExt315332333Tests
{
    private const string RelayUrl = "https://relay.example/ohttp";

    private const string KeysUrl = "https://example.com/.well-known/ohttp-gateway";

    [TestMethod]
    [DataRow(true, false, "(-L)")]
    [DataRow(false, true, "(-c)")]
    public async Task ExecuteAsync_FollowingRedirectsOrACookieJar_FailsWithExit2WithoutContactingAnyone(bool follow, bool jar, string named)
    {
        FakeObliviousServers servers = new();

        TransferResult result = await RunAsync(servers, new HttpRequestOptions { FollowRedirects = follow, MaySendStoredCookies = jar }, new MemoryStream());

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, named);
        Assert.IsEmpty(servers.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_Answer_ReportsItsSizesAndVersion()
    {
        FakeObliviousServers servers = new() { BinaryResponse = FakeObliviousServers.KnownLengthResponse(200, [new("content-type", "text/plain")], "inner-ok\n") };
        using MemoryStream head = new();

        TransferResult result = await RunAsync(servers, new HttpRequestOptions(), head);

        Assert.AreEqual(9, result.Report!.DownloadSize);
        Assert.AreEqual(9, result.Report.DeliveredSize);
        Assert.AreEqual(head.Length, result.Report.HeaderSize);
        Assert.AreEqual(3, result.Report.UploadSize);
        Assert.AreEqual(new Version(1, 1), result.Report.HttpVersion);
        Assert.IsNull(result.Report.RedirectUrl);
    }

    [TestMethod]
    [DataRow(302, "/final", "http://tgt.example:8080/final")]
    [DataRow(307, "https://other.example/x", "https://other.example/x")]
    [DataRow(201, "/final", null)]
    [DataRow(302, null, null)]
    [DataRow(302, "http://[", null)]
    public async Task ExecuteAsync_RedirectAnswer_IsNotFollowedAndItsTargetIsReported(int status, string? location, string? redirectUrl)
    {
        FakeObliviousServers servers = new() { BinaryResponse = FakeObliviousServers.KnownLengthResponse(status, location is null ? [] : [new("location", location)], "moved") };

        TransferResult result = await RunAsync(servers, new HttpRequestOptions(), new MemoryStream());

        Assert.AreEqual(redirectUrl, result.Report!.RedirectUrl);
        Assert.HasCount(2, servers.Sent);
    }

    private static async Task<TransferResult> RunAsync(FakeObliviousServers servers, HttpRequestOptions http, Stream head)
    {
        TransferContext context = new() { Url = CurlUrl.Parse("http://tgt.example:8080/a"), Output = new MemoryStream(), HeaderOutput = head, Http = http, PostData = "x=1"u8.ToArray() };
        return await new ObliviousHttpTransferHook(RelayUrl, KeysUrl).ExecuteAsync(context, servers.Invoke);
    }
}
