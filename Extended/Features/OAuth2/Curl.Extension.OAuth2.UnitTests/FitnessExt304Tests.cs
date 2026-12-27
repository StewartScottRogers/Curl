using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.OAuth2.Cache;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Fitness finding EXT-304 (BL-7462): a token holding a character outside RFC 6749 appendix A's <c>VSCHAR</c> is refused
/// before the transfer runs, so the resource server receives no byte, whether the endpoint or the cache file gave it.
/// </summary>
[TestClass]
public sealed class FitnessExt304Tests
{
    private const string Refusal =
        "The token endpoint gave an answer curl cannot use: The body's \"access_token\" holds a character other than printable ASCII.";

    [TestMethod]
    [DataRow(@"T\r\n\r\nDELETE /smuggled HTTP/1.1\r\nHost: x\r\nX-A: ")]
    [DataRow(@"T\r\nX-Injected: yes")]
    [DataRow(@"T\nX-Injected: yes")]
    [DataRow(@"T\u0000U")]
    [DataRow(@"T\u007fU")]
    [DataRow(@"T\u00e9U")]
    public async Task ExecuteAsync_AccessTokenOutsideVschar_FailsWithWeirdServerReplyAndNeverSendsTheTransfer(string token)
    {
        using var directory = new CacheTestDirectory();
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Token(token)));

        var (result, sent) = await RunAsync(connector, directory.Path);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(Refusal, result.ErrorMessage);
        Assert.IsEmpty(sent);
        Assert.IsFalse(File.Exists(directory.Combine(OAuth2TokenCacheFile.FileName)));
    }

    [TestMethod]
    public async Task ExecuteAsync_RefreshTokenOutsideVschar_IsRefusedToo()
    {
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Json("""{"access_token":"T","token_type":"Bearer","refresh_token":"r\r\n"}""")));

        var (result, sent) = await RunAsync(connector, null);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.IsEmpty(sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_EverySpaceToTildeToken_IsSent()
    {
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Token("a b~!")));

        var (result, sent) = await RunAsync(connector, null);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "Authorization: Bearer a b~!" }, sent);
    }

    [TestMethod]
    [DataRow(@"T\r\nX-Injected: yes", "r")]
    [DataRow("T", @"r\n")]
    public async Task ExecuteAsync_CachedTokenOutsideVschar_AsksTheEndpointAgainAndSendsOnlyItsToken(string access, string refresh)
    {
        using var directory = new CacheTestDirectory();
        await File.WriteAllTextAsync(directory.Combine(OAuth2TokenCacheFile.FileName), CacheFile(access, refresh));
        var connector = new QueuedConnector(new RecordedConnection(FlowResponses.Token("fresh")));

        var (result, sent) = await RunAsync(connector, directory.Path);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(1, connector.ConnectCount);
        CollectionAssert.AreEqual(new[] { "Authorization: Bearer fresh" }, sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_CachedTokenWithNoRefreshTokenAndACleanAccessToken_IsStillSent()
    {
        using var directory = new CacheTestDirectory();
        await File.WriteAllTextAsync(directory.Combine(OAuth2TokenCacheFile.FileName), CacheFile("kept", null));
        var connector = new QueuedConnector();

        var (_, sent) = await RunAsync(connector, directory.Path);

        CollectionAssert.AreEqual(new[] { "Authorization: Bearer kept" }, sent);
    }

    // The file as an older build wrote it; the arguments are JSON string contents.
    private static string CacheFile(string access, string? refresh) =>
        $$"""
        {"version":1,"entries":[{"token_endpoint":"https://server.example.com/token","client_id":"cid","scope":null,"grant":"client_credentials",
        "access_token":"{{access}}","token_type":"Bearer","expires_at":null,"refresh_token":{{(refresh is null ? "null" : "\"" + refresh + "\"")}},"granted_scope":null}]}
        """;

    private static async Task<(TransferResult Result, List<string> Sent)> RunAsync(QueuedConnector connector, string? cacheDirectory)
    {
        var hook = OAuth2Options.ActivatedBy(OAuth2OptionsTests.Given(
            ("oauth2-client-credentials", "https://server.example.com/token"), ("oauth2-client-id", "cid"), ("oauth2-client-secret", "s"), ("oauth2-token-cache", cacheDirectory ?? string.Empty)))!;
        List<string> sent = [];
        var result = await hook.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("https://api.example.com/resource"), Output = new MemoryStream(), Http = new Curl.Protocol.Abstractions.HttpRequestOptions() },
            new TransferHookServices(connector, new RecordedListener(ListenResult.Failed(CurlExitCode.CouldntConnect, "no"))),
            context =>
            {
                sent.AddRange(context.Http!.Headers);
                return ValueTask.FromResult(TransferResult.Success(0));
            });
        return (result, sent);
    }
}
