using Curl.Extension.OAuth2.Cache;
using Curl.Extension.OAuth2.Flows;
using Curl.Extension.OAuth2.Http;
using Curl.Extension.OAuth2.Options;
using Curl.Extension.OAuth2.Wire;

namespace Curl.Extension.OAuth2;

/// <summary>
/// Pins EXT-190: the token cache key holds the grant, so a device or PKCE token (a user's) never stands in for a client
/// credentials token (the application's own), nor the reverse, though endpoint, client and scope are the same (ADR-1034).
/// </summary>
[TestClass]
public sealed class FitnessExt190Tests
{
    private const string TokenUrl = "https://server.example.com/token";

    private static readonly DateTimeOffset Start = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    [DataRow("oauth2-client-credentials", "client_credentials")]
    [DataRow("oauth2-device", "urn:ietf:params:oauth:grant-type:device_code")]
    [DataRow("oauth2-pkce", "authorization_code")]
    public void CacheKey_EachFlowOption_HoldsItsOwnGrant(string flowOption, string expectedGrant)
    {
        var configuration = OAuth2Configuration.Read(
            OAuth2OptionsTests.Given(
                (flowOption, TokenUrl), ("oauth2-client-id", "app1"), ("oauth2-device-url", "https://server.example.com/device"),
                ("oauth2-authorize-url", "https://server.example.com/authorize")),
            "/default");

        Assert.AreEqual(expectedGrant, configuration?.Request.CacheKey.Grant);
    }

    [TestMethod]
    public async Task GetTokenAsync_ClientCredentialsTokenCached_DeviceRunRunsItsOwnFlowAndKeepsBothTokens()
    {
        using var directory = new CacheTestDirectory();
        var source = new OAuth2CachedTokenSource(NewCache(directory));
        var applicationFlow = new CountingFlow(OAuth2FlowResult.Issued(Token("AT-SECRET-123")));
        var deviceFlow = new CountingFlow(OAuth2FlowResult.Issued(Token("AT-DEVICE-777")));

        var application = await source.GetTokenAsync(RequestFor("client_credentials"), applicationFlow, CancellationToken.None);
        var device = await source.GetTokenAsync(RequestFor("urn:ietf:params:oauth:grant-type:device_code"), deviceFlow, CancellationToken.None);
        var applicationAgain = await source.GetTokenAsync(RequestFor("client_credentials"), applicationFlow, CancellationToken.None);
        var deviceAgain = await source.GetTokenAsync(RequestFor("urn:ietf:params:oauth:grant-type:device_code"), deviceFlow, CancellationToken.None);

        Assert.AreEqual("AT-SECRET-123", application.Token?.AccessToken);
        Assert.AreEqual("AT-DEVICE-777", device.Token?.AccessToken);
        Assert.AreEqual("AT-SECRET-123", applicationAgain.Token?.AccessToken);
        Assert.AreEqual("AT-DEVICE-777", deviceAgain.Token?.AccessToken);
        Assert.AreEqual(1, applicationFlow.Runs);
        Assert.AreEqual(1, deviceFlow.Runs);
    }

    [TestMethod]
    public async Task ReadAsync_EntryWrittenBeforeTheKeyHeldTheGrant_IsFoundByNoGrant()
    {
        using var directory = new CacheTestDirectory();
        var file = new OAuth2TokenCacheFile(directory.Path);
        var legacy = """
            {"version":1,"entries":[{"token_endpoint":"https://server.example.com/token","client_id":"app1","scope":null,
            "access_token":"OLD","token_type":"Bearer","expires_at":null,"refresh_token":null,"granted_scope":null}]}
            """;
        await File.WriteAllTextAsync(file.FilePath, legacy);

        var read = await file.ReadAsync(CancellationToken.None);

        Assert.HasCount(1, read);
        Assert.IsFalse(read.ContainsKey(RequestFor("client_credentials").CacheKey));
        Assert.IsFalse(read.ContainsKey(RequestFor("urn:ietf:params:oauth:grant-type:device_code").CacheKey));
    }

    private static OAuth2FlowRequest RequestFor(string grant) =>
        new(new Uri(TokenUrl), new OAuth2Client("app1", "APPSECRET", OAuth2ClientAuthentication.Basic), null) { Grant = grant };

    private static OAuth2TokenResponse Token(string accessToken) => new(accessToken, "Bearer", 3600, null, null);

    private static OAuth2TokenCache NewCache(CacheTestDirectory directory) =>
        new(new OAuth2TokenCacheFile(directory.Path), new OAuth2HttpClient(new RecordedConnector(new RecordedConnection(null))), new SetTimeProvider(Start));
}
