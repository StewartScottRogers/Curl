using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins STD-350 (BL-6505): after a redirect, <c>%{url_effective}</c> shows the target's host with its percent
/// escapes decoded, as curl 8.23.0 does (<c>local%68ost</c> is <c>localhost</c>, <c>b%C3%BCcher</c> is <c>bücher</c>).
/// </summary>
[TestClass]
public sealed class FitnessStd350Tests
{
    [TestMethod]
    public async Task FollowAsync_LocationWithEscapedHost_ReportsTheDecodedHostAsEffectiveUrl()
    {
        TransferResult result = await FollowAsync("http://local%68ost:43081/pct");

        Assert.AreEqual("http://localhost:43081/pct", result.Report!.EffectiveUrl);
    }

    [TestMethod]
    public async Task FollowAsync_LocationWithEscapedUtf8Host_ReportsTheDecodedTextAsEffectiveUrl()
    {
        TransferResult result = await FollowAsync("http://b%C3%BCcher.localhost:43081/x");

        Assert.AreEqual("http://bücher.localhost:43081/x", result.Report!.EffectiveUrl);
    }

    [TestMethod]
    public async Task FollowAsync_LocationWithEscapesOutsideTheHost_KeepsThemAndTheHostCase()
    {
        TransferResult result = await FollowAsync("http://LOCAL%68ost:43081/a%20b?q=%41");

        Assert.AreEqual("http://LOCALhost:43081/a%20b?q=%41", result.Report!.EffectiveUrl);
    }

    [TestMethod]
    [DataRow("http://local%68ost:80/p", false, "http://localhost:80/p")]
    [DataRow("http://local%68ost/p", false, "http://localhost/p")]
    [DataRow("http://local%68ost", false, "http://localhost")]
    [DataRow("http://u%41:p%41@local%68ost:80/p%41", false, "http://u%41:p%41@localhost:80/p%41")]
    [DataRow("http://[fe80::1%25eth0]:80/", false, "http://[fe80::1%25eth0]:80/")]
    [DataRow("http://a%zzb%4/", false, "http://a%zzb%4/")]
    [DataRow("http://a%4", false, "http://a%4")]
    [DataRow("http://plain:80/%41", false, "http://plain:80/%41")]
    [DataRow("nohost%41", false, "nohost%41")]
    [DataRow("http://b%C3%BC", true, "http://bÃ¼")]
    public void HostPercentDecoded_DecodesOnlyTheHost(string target, bool headerBytes, string expected) =>
        Assert.AreEqual(expected, RedirectFollower.HostPercentDecoded(target, headerBytes));

    private static Task<TransferResult> FollowAsync(string location) =>
        new RedirectFollower(new ProtocolDispatcher([new Redirecting(location)]))
            .FollowAsync(
                new TransferContext
                {
                    Url = CurlUrl.Parse("http://127.0.0.1:43080/"),
                    Output = Stream.Null,
                    Http = new HttpRequestOptions { FollowRedirects = true },
                    TimeProvider = TimeProvider.System,
                },
                new RedirectPolicy())
            .AsTask();

    /// <summary>Serves http: the first call redirects to <paramref name="location" />, the second answers 200.</summary>
    private sealed class Redirecting(string location) : IProtocolHandler
    {
        private int calls;

        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) =>
            ValueTask.FromResult(calls++ == 0
                ? TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 302, RedirectUrl = location } }
                : TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 200 } });
    }
}
