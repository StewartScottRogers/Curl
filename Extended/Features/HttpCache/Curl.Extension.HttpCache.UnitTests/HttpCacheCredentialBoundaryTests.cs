using System.Net;
using System.Text;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.HttpCache;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>RFC 9111 §3.5: a stored response is reused only for a request with the same credentials (BL-6379, EXT-147, ADR-1541).</summary>
[TestClass]
public sealed class HttpCacheCredentialBoundaryTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Path.Combine(Path.GetTempPath(), "httpcache-cred-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void DeleteDirectory()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_AResponseStoredForOneUser_IsNotServedToAnotherUserOrToNone_Rfc9111Section3_5()
    {
        await GetAsync(Alice());

        Assert.IsTrue(await ReachesOriginAsync(Bob()));
        Assert.IsTrue(await ReachesOriginAsync(None()));
    }

    [TestMethod]
    public async Task ExecuteAsync_AResponseStoredForOneUser_IsServedToTheSameUserAgain()
    {
        await GetAsync(Alice());

        Assert.IsFalse(await ReachesOriginAsync(Alice()));
    }

    [TestMethod]
    public async Task ExecuteAsync_EachUserKeepsHisOwnEntry()
    {
        await GetAsync(Alice(), "alice body");
        await GetAsync(Bob(), "bob body");

        var alice = Alice();
        var bob = Bob();
        await Hook().ExecuteAsync(alice, Unreachable);
        await Hook().ExecuteAsync(bob, Unreachable);

        Assert.AreEqual("alice body", Text(alice.Output));
        Assert.AreEqual("bob body", Text(bob.Output));
    }

    [TestMethod]
    public async Task ExecuteAsync_AResponseStoredWithNoCredentials_IsStillServedToARequestWithNone()
    {
        await GetAsync(None());

        Assert.IsFalse(await ReachesOriginAsync(None()));
    }

    [TestMethod]
    public async Task ExecuteAsync_AResponseStoredWithNoCredentials_IsNotServedToARequestWithCredentials()
    {
        await GetAsync(None());

        Assert.IsTrue(await ReachesOriginAsync(Alice()));
    }

    [TestMethod]
    public async Task ExecuteAsync_AWrongPasswordForTheSameUser_IsNotServedTheStoredResponse()
    {
        await GetAsync(Alice());

        Assert.IsTrue(await ReachesOriginAsync(Context(credentials: new NetworkCredential("alice", "WRONG"))));
    }

    [TestMethod]
    public async Task ExecuteAsync_EveryWayToAuthenticate_KeysTheEntryOnItsOwn()
    {
        var ways = new Func<TransferContext>[]
        {
            () => Context(credentials: new NetworkCredential("carol", "pw")),
            () => Context(url: "http://dave:pw@example.com/r"),
            () => Context(http: new HttpRequestOptions { Headers = ["authorization: Basic ZXZl"] }),
            () => Context(http: new HttpRequestOptions { BearerToken = "token-1" }),
            () => Context(http: new HttpRequestOptions { AwsSigV4 = "aws:amz:us-east-1:s3" }),
        };

        for (var stored = 0; stored < ways.Length; stored++)
        {
            DeleteDirectory();
            await GetAsync(ways[stored]());
            for (var asked = 0; asked < ways.Length; asked++)
            {
                Assert.AreEqual(asked != stored, await ReachesOriginAsync(ways[asked]()), $"stored way {stored}, asked way {asked}");
            }

            Assert.IsTrue(await ReachesOriginAsync(None()), "no credentials never reuse it");
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_AnotherSchemeOfCredentialWithTheSameText_DoesNotShareTheEntry()
    {
        await GetAsync(Context(http: new HttpRequestOptions { BearerToken = "abc" }));

        Assert.IsTrue(await ReachesOriginAsync(Context(http: new HttpRequestOptions { AwsSigV4 = "abc" })));
    }

    [TestMethod]
    public async Task ExecuteAsync_TheCacheDirectory_HoldsNoCredentialInClearOrEncoded()
    {
        await GetAsync(Context(
            credentials: new NetworkCredential("alice", "s3cr3t-pa55"),
            http: new HttpRequestOptions { Headers = ["Authorization: Bearer tok-9z9"], BearerToken = "tok-9z9" }));

        var everything = string.Concat(Directory.EnumerateFiles(_directory)
            .Select(file => Path.GetFileName(file) + Encoding.Latin1.GetString(File.ReadAllBytes(file))));
        foreach (var secret in new[] { "alice", "s3cr3t-pa55", "tok-9z9", Convert.ToBase64String("alice:s3cr3t-pa55"u8), Convert.ToHexStringLower("s3cr3t-pa55"u8) })
        {
            Assert.IsFalse(everything.Contains(secret, StringComparison.OrdinalIgnoreCase), secret);
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_AnUnsafeMethodWithNoCredentials_RemovesTheEntriesStoredForEveryUser_Rfc9111Section4_4()
    {
        await GetAsync(Alice());
        await GetAsync(Bob());
        await GetAsync(None());

        await Hook().ExecuteAsync(
            Context(http: new HttpRequestOptions { CustomMethod = "DELETE" }),
            _ => ValueTask.FromResult(TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 204 } }));

        Assert.IsTrue(await ReachesOriginAsync(Alice()));
        Assert.IsTrue(await ReachesOriginAsync(Bob()));
        Assert.IsTrue(await ReachesOriginAsync(None()));
    }

    [TestMethod]
    public void CredentialMaterialOf_ARequestWithNoCredentials_IsNull()
    {
        Assert.IsNull(CacheableRequest.CredentialMaterialOf(None(), new HttpRequestOptions()));
        Assert.IsNull(CacheableRequest.CredentialMaterialOf(Context(url: "http://example.com/r"), new HttpRequestOptions { Headers = ["Accept: */*"] }));
    }

    [TestMethod]
    public void CredentialMaterialOf_AUrlWithOnlyAPasswordOrOnlyAUser_IsNotNull()
    {
        Assert.IsNotNull(CacheableRequest.CredentialMaterialOf(Context(url: "http://:pw@example.com/r"), new HttpRequestOptions()));
        Assert.IsNotNull(CacheableRequest.CredentialMaterialOf(Context(url: "http://user@example.com/r"), new HttpRequestOptions()));
    }

    [TestMethod]
    public void For_WithCredentialMaterial_IsTheUriKeyAHyphenAndTheSha256OfTheMaterial()
    {
        var uri = new Uri("http://example.com/a");

        var key = CacheKey.For("GET", uri, "credentials=alice:pa");

        Assert.AreEqual(CacheKey.For("GET", uri), CacheKey.For("GET", uri, null));
        Assert.AreEqual(CacheKey.UriPrefix("GET", uri) + "-" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("credentials=alice:pa"u8)), key);
        Assert.AreNotEqual(key, CacheKey.For("GET", uri, "credentials=bob:pa"));
    }

    private static Func<ITransferContext, ValueTask<TransferResult>> Unreachable => _ => throw new AssertFailedException("The origin was contacted.");

    private static TransferContext Alice() => Context(credentials: new NetworkCredential("alice", "pa"));

    private static TransferContext Bob() => Context(credentials: new NetworkCredential("bob", "WRONG"));

    private static TransferContext None() => Context();

    private static string Text(Stream stream) => Encoding.Latin1.GetString(((MemoryStream)stream).ToArray());

    private ITransferHook Hook() => HttpCacheExtension.HookFor(new(new Dictionary<string, string> { [HttpCacheExtension.Option.Name] = _directory }))!;

    private async Task GetAsync(TransferContext context, string body = "stored") =>
        await Hook().ExecuteAsync(context, async given =>
        {
            await given.HeaderOutput!.WriteAsync(Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nCache-Control: max-age=600\r\n\r\n"));
            await given.Output.WriteAsync(Encoding.Latin1.GetBytes(body));
            return TransferResult.Success(body.Length) with
            {
                Report = new TransferReport { ResponseCode = 200, ResponseHeaders = [new("Cache-Control", "max-age=600")] },
            };
        });

    /// <summary>True when the request was not answered from the cache.</summary>
    private async Task<bool> ReachesOriginAsync(TransferContext context)
    {
        var reached = false;
        await Hook().ExecuteAsync(context, given =>
        {
            reached = true;
            return ValueTask.FromResult(TransferResult.Success(0));
        });
        return reached;
    }

    private static TransferContext Context(
        NetworkCredential? credentials = null,
        HttpRequestOptions? http = null,
        string url = "http://example.com/r") => new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            DumpHeaderOutput = new MemoryStream(),
            Http = http ?? new HttpRequestOptions(),
            Credentials = credentials,
            TimeProvider = new FixedTimeProvider(Noon.AddSeconds(1)),
        };
}
