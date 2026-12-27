using System.Security.Cryptography;
using Curl.Extension.Composition;

namespace Curl.Extension.HttpCache.UnitTests;

/// <summary>
/// Fitness findings EXT-305 and EXT-307 (BL-7464, ADR-2002): a cache hit passes every hook a download passes, and a
/// cached redirect <c>-L</c> follows is asked for again.
/// </summary>
[TestClass]
public sealed class FitnessExt305And307Tests
{
    private const string Url = "http://127.0.0.1:27305/target";

    private string _directory = null!;

    [TestInitialize]
    public void CreateDirectory() => _directory = Directory.CreateTempSubdirectory("httpcache-ext307-").FullName;

    [TestCleanup]
    public void DeleteDirectory() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public void Catalogue_TheCacheIsTheLastTransferHook_SoNoHookIsSkippedByAHit_Adr2002()
    {
        var last = ExtensionTransferHookCatalogue.Entries[^1].Method;

        Assert.AreEqual(typeof(HttpCacheExtension), last.DeclaringType, "add a new hook above --cache-dir's line");
    }

    [TestMethod]
    public async Task ExecuteAsync_AHitWhoseChecksumDoesNotMatch_Exits61WithoutTheOrigin_Ext307()
    {
        var origin = Origin();
        await origin.RunAsync(Url);
        origin.Options["checksum"] = "sha256:" + Convert.ToHexStringLower(SHA256.HashData("another file"u8));

        var (result, _) = await origin.RunAsync(Url);

        Assert.AreEqual(CurlExitCode.BadContentEncoding, result.ExitCode, result.ErrorMessage);
        Assert.HasCount(1, origin.Requests);
    }

    [TestMethod]
    public async Task ExecuteAsync_AHitWithAnUnreadableSigstoreBundle_Fails_Ext307()
    {
        var origin = Origin();
        await origin.RunAsync(Url);
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var bundle = Path.Combine(_directory, "bundle.json");
        var publicKey = Path.Combine(_directory, "pub.pem");
        await File.WriteAllTextAsync(bundle, "{}");
        await File.WriteAllTextAsync(publicKey, key.ExportSubjectPublicKeyInfoPem());
        origin.Options["sigstore-bundle"] = bundle;
        origin.Options["sigstore-key"] = publicKey;

        var (result, _) = await origin.RunAsync(Url);

        Assert.AreNotEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_AHitWhoseContentDigestDoesNotMatch_Fails()
    {
        var origin = Origin();
        origin.Replies["/target"] = ["200", "TARGET\n", HookedCacheTransfer.Fresh, "Content-Digest: sha-256=:" + Convert.ToBase64String(SHA256.HashData("another body"u8)) + ":"];
        await origin.RunAsync(Url);
        origin.Options["content-digest"] = string.Empty;

        var first = await origin.RunAsync(Url);
        var second = await origin.RunAsync(Url);

        Assert.AreEqual(CurlExitCode.RecvError, first.Result.ExitCode, first.Result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.RecvError, second.Result.ExitCode, second.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ACompressedTransferWithAContentCodedBodyTap_IsNotCached_Adr2002()
    {
        var origin = Origin();
        var http = new Curl.Protocol.Abstractions.HttpRequestOptions { Compressed = true, ContentCodedBodyTap = Stream.Null };

        await origin.RunAsync(Url, http);
        await origin.RunAsync(Url, http);

        Assert.HasCount(2, origin.Requests);
    }

    [TestMethod]
    public async Task ExecuteAsync_ASecondFollowedRedirect_IsAskedForAgainRatherThanAnsweredEmpty_Ext305()
    {
        var origin = Redirecting();
        var follow = new Curl.Protocol.Abstractions.HttpRequestOptions { FollowRedirects = true };
        await origin.RunAsync("http://127.0.0.1:27305/redir", follow);

        var (result, _) = await origin.RunAsync("http://127.0.0.1:27305/redir", follow);

        Assert.AreEqual(301, result.Report!.ResponseCode);
        Assert.HasCount(2, origin.Requests);
    }

    [TestMethod]
    public async Task ExecuteAsync_ARedirectStoredWithoutLocationFollowing_IsNotUsedByDashL_Ext305()
    {
        var origin = Redirecting();
        var url = "http://127.0.0.1:27305/redir";
        var stored = await origin.RunAsync(url);
        var repeated = await origin.RunAsync(url);
        await origin.RunAsync(url, new Curl.Protocol.Abstractions.HttpRequestOptions { FollowRedirects = true });
        var after = await origin.RunAsync(url);

        Assert.AreEqual("moved\n", stored.Body);
        Assert.AreEqual("moved\n", repeated.Body);
        Assert.AreEqual("moved\n", after.Body);
        Assert.AreEqual(301, after.Result.Report!.ResponseCode);
        Assert.HasCount(2, origin.Requests);
    }

    private HookedCacheTransfer Origin()
    {
        var origin = new HookedCacheTransfer(Path.Combine(_directory, "cache"));
        origin.Replies["/target"] = ["200", "TARGET\n", HookedCacheTransfer.Fresh];
        return origin;
    }

    private HookedCacheTransfer Redirecting()
    {
        var origin = Origin();
        origin.Replies["/redir"] = ["301", "moved\n", HookedCacheTransfer.Fresh, "Location: /target"];
        return origin;
    }
}
