using Curl.Api.Options.Http;
using Curl.Core.FileSystem;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;
using HttpVersion = Curl.Api.Options.Http.HttpVersion;

namespace Curl.Engine;

/// <summary>
/// Pins when a stored <c>h3</c> alt-svc entry switches a transfer to HTTP/3 (BL-5549, ADR-1309): on every platform (ADR-1659), with no
/// version option, and with <c>--http3</c> and <c>--http3-only</c>, but not with <c>--http1.1</c> or <c>--http2</c>.
/// </summary>
[TestClass]
public sealed class AltSvcTransferCacheH3SwitchTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    /// <summary>On every platform, Windows included (ADR-1659, the official curl 8.24.0 build has HTTP/2 and HTTP/3): with no version option an <c>h2</c> or <c>h3</c> entry for another port is used (STD-479).</summary>
    [TestMethod]
    [DataRow("h3=\":8443\"", "h3")]
    [DataRow("h2=\":8443\"", "h2")]
    public async Task ApplyTo_NoVersionOption_UsesAnH2OrH3EntryForAnotherPort(string header, string expectedAlpn)
    {
        AltSvcTransferCache cache = await AltSvcTransferCache.OpenAsync(new EasyHttpOptions { AltSvc = string.Empty }, [], new NoFileSystem(), TimeProvider.System);
        cache.StoreFromResponse(CurlUrl.Parse("https://h.test/"), header, System.Net.HttpVersion.Version11, DateTimeOffset.UtcNow);

        AltSvcRoute? actual = cache.ApplyTo(CurlUrl.Parse("https://h.test/"), new HttpRequestOptions()).AltSvcRoute;
        Diagnostics.Act("route", actual);

        Assert.IsNotNull(actual);
        Assert.AreEqual(expectedAlpn, actual.Alternative.Alpn);
        Assert.AreEqual("h.test", actual.Alternative.Host);
        Assert.AreEqual(8443, actual.Alternative.Port);
    }

    [TestMethod]
    public void LookupOf_NoVersionOption_AllowsEveryVersionOnEveryPlatform()
    {
        string actual = string.Join(",", AltSvcTransferCache.LookupOf(HttpVersion.None).Allowed.Order());
        Diagnostics.Act("allowed", actual);

        Assert.AreEqual("H1,H2,H3", actual);
    }
    [TestMethod]
    [DataRow(HttpVersion.None, true, true, DisplayName = "no option, learned over h2")]
    [DataRow(HttpVersion.None, false, true, DisplayName = "no option, learned over h1")]
    [DataRow(HttpVersion.Http3, false, true, DisplayName = "--http3 finds it")]
    [DataRow(HttpVersion.Http2, true, false, DisplayName = "--http2 ignores it")]
    [DataRow(HttpVersion.Http11, false, false, DisplayName = "--http1.1 ignores it")]
    public async Task ApplyTo_StoredH3EntryForAnotherPort_SwitchesToHttp3AlonePerTheVersionOption(HttpVersion option, bool learnedOverH2, bool switches)
    {
        Diagnostics.Arrange("option and learned over", $"{option} {learnedOverH2}");
        AltSvcTransferCache cache = await AltSvcTransferCache.OpenAsync(new EasyHttpOptions { AltSvc = string.Empty, HttpVersion = option }, [], new NoFileSystem(), TimeProvider.System);
        cache.StoreFromResponse(CurlUrl.Parse("https://h.test/"), "h3=\":8443\"", learnedOverH2 ? System.Net.HttpVersion.Version20 : System.Net.HttpVersion.Version11, DateTimeOffset.UtcNow);

        HttpRequestOptions actual = cache.ApplyTo(CurlUrl.Parse("https://h.test/"), new HttpRequestOptions());
        Diagnostics.Act("route", actual.AltSvcRoute);

        Assert.AreEqual(switches, actual.AltSvcRoute is not null);
        Assert.AreEqual(switches, actual.Version == HttpVersionPreference.Http3Only);
    }

    /// <summary>A file system the cache must never touch: an empty <c>--alt-svc</c> name reads and writes nothing.</summary>
    private sealed class NoFileSystem : IFileSystem
    {
        public ValueTask<FileOpenResult> OpenForReadAsync(string path, CancellationToken cancellationToken) => throw new NotSupportedException();

        public ValueTask<FileOpenResult> OpenForWriteAsync(string path, FileWriteMode mode, UnixFileMode createMode, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
