using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness finding EXT-147 (BL-6459, ADR-1541): credentials another extension's hook adds after the <c>--cache-dir</c>
/// hook keyed the request (<c>--user-from-keychain</c>, the OAuth 2.0 flows, <c>--privacy-pass</c>) still partition the
/// cache, because the options that choose them are part of the key.
/// </summary>
[TestClass]
public sealed class FitnessExt147Tests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Path.Combine(Path.GetTempPath(), "httpcache-ext147-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteDirectory()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_AResponseFetchedWithAKeychainCredential_IsNotServedToNoCredentialsOrAnotherKeychainEntry()
    {
        await GetAsync(Options(("user-from-keychain", "ck-alice")));

        Assert.IsTrue(await ReachesOriginAsync(Options()), "no credentials");
        Assert.IsTrue(await ReachesOriginAsync(Options(("user-from-keychain", "ck-kuser"))), "another keychain entry");
        Assert.IsFalse(await ReachesOriginAsync(Options(("user-from-keychain", "ck-alice"))), "the same keychain entry hits");
    }

    [TestMethod]
    public async Task ExecuteAsync_AResponseFetchedWithAnOAuth2FlowToken_IsNotServedToARequestWithNoCredentials()
    {
        (string, string)[] flow =
        [
            ("oauth2-token-cache", string.Empty),
            ("oauth2-client-credentials", "http://127.0.0.1:26001/token"),
            ("oauth2-client-id", "cid"),
            ("oauth2-client-secret", "S"),
        ];
        await GetAsync(Options(flow));

        Assert.IsTrue(await ReachesOriginAsync(Options()), "no credentials");
        Assert.IsTrue(await ReachesOriginAsync(Options([.. flow[..3], ("oauth2-client-secret", "OTHER")])), "another client secret");
        Assert.IsFalse(await ReachesOriginAsync(Options(flow)), "the same flow hits");
    }

    [TestMethod]
    public async Task ExecuteAsync_AResponseStoredWithNoCredentials_IsNotServedToAnyCredentialSupplyingOption()
    {
        await GetAsync(Options());

        foreach (var name in new[]
        {
            "user-from-keychain", "oauth2-client-credentials", "oauth2-device", "oauth2-pkce", "oauth2-client-id",
            "oauth2-client-secret", "oauth2-scope", "oauth2-device-url", "oauth2-authorize-url", "privacy-pass",
        })
        {
            Assert.IsTrue(await ReachesOriginAsync(Options((name, "x"))), name);
        }

        Assert.IsFalse(await ReachesOriginAsync(Options(("oauth2-token-cache", "dir"))), "the token cache directory is not a credential");
    }

    [TestMethod]
    public void MaterialOf_LabelsEachGivenCredentialOptionAndIsNullForNone()
    {
        Assert.IsNull(CredentialSupplyingOptions.MaterialOf(Values()));
        Assert.IsNull(CredentialSupplyingOptions.MaterialOf(Values(("cache-dir", "d"), ("oauth2-token-cache", "t"))));
        Assert.AreEqual(
            "user-from-keychain=ck\noauth2-scope=read",
            CredentialSupplyingOptions.MaterialOf(Values(("oauth2-scope", "read"), ("user-from-keychain", "ck"))));
    }

    [TestMethod]
    public void CredentialMaterialOf_OptionMaterial_IsLabelledApartFromTheRequestsOwnCredentials()
    {
        var context = Context();

        Assert.AreEqual("options=user-from-keychain=ck", CacheableRequest.CredentialMaterialOf(context, context.Http!, "user-from-keychain=ck"));
    }

    private static Abstractions.ExtensionOptionValues Values(params (string Name, string Value)[] given) =>
        new(given.ToDictionary(pair => pair.Name, pair => pair.Value));

    private Abstractions.ExtensionOptionValues Options(params (string Name, string Value)[] given) =>
        Values([.. given, (HttpCacheExtension.Option.Name, _directory)]);

    private static async Task GetAsync(Abstractions.ExtensionOptionValues values) =>
        await HttpCacheExtension.HookFor(values)!.ExecuteAsync(Context(), async given =>
        {
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: max-age=600\r\n\r\n"));
            await given.Output.WriteAsync("stored"u8.ToArray());
            return TransferResult.Success(6) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=600")] },
            };
        });

    /// <summary>True when the request was not answered from the cache.</summary>
    private static async Task<bool> ReachesOriginAsync(Abstractions.ExtensionOptionValues values)
    {
        var reached = false;
        await HttpCacheExtension.HookFor(values)!.ExecuteAsync(Context(), given =>
        {
            reached = true;
            return ValueTask.FromResult(TransferResult.Success(0));
        });
        return reached;
    }

    private static TransferContext Context() => new()
    {
        Url = CurlUrl.Parse("http://127.0.0.1:26001/s1?hdr=Cache-Control:max-age=600"),
        Output = new MemoryStream(),
        HeaderOutput = new MemoryStream(),
        DumpHeaderOutput = new MemoryStream(),
        Http = new HttpRequestOptions(),
        TimeProvider = new FixedTimeProvider(Noon.AddSeconds(1)),
    };
}
