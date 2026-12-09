using Curl.Core.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins STD-380 (BL-6567): a redirect refused because its absolute <c>Location</c> host is not valid
/// UTF-8 (<c>caf\xE9.localhost</c>) still moves <c>%{url_effective}</c> to that target and reports
/// <c>Issue another request to this URL</c> to <c>-v</c> before exiting 3, as curl 8.23.0 does.
/// </summary>
[TestClass]
public sealed class FitnessStd380Tests
{
    private const string Start = "http://127.0.0.1:18870/a/";

    [TestMethod]
    [DataRow("http://café.localhost:18871/")]
    [DataRow("http://b%FCcher.localhost:18871/")]
    public async Task FollowAsync_RefusedNonUtf8Host_MovesEffectiveUrlAndReportsTheIssueLine(string location)
    {
        RecordingTransferEvents events = new();
        string marked = HeaderByteText.Mark(location);

        TransferResult result = await FollowAsync(marked, events);

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual(1, result.Report!.RedirectCount);
        StringAssert.Contains(result.Report.EffectiveUrl, ".localhost:18871/", StringComparison.Ordinal);
        CollectionAssert.Contains(events.Infos, "Issue another request to this URL: '" + location + "'");
    }

    [TestMethod]
    public async Task FollowAsync_UnparsableTargetThatIsNotAHostConversionFailure_KeepsTheOriginalEffectiveUrl()
    {
        RecordingTransferEvents events = new();

        TransferResult result = await FollowAsync("http://[::1/", events);

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual(Start, result.Report!.EffectiveUrl ?? Start);
        Assert.AreEqual(0, events.Infos.Count(line => line.StartsWith("Issue another", StringComparison.Ordinal)));
    }

    private static Task<TransferResult> FollowAsync(string location, RecordingTransferEvents events) =>
        new RedirectFollower(new ProtocolDispatcher([new Scripted(location)]))
            .FollowAsync(
                new TransferContext
                {
                    Url = CurlUrl.Parse(Start),
                    Output = Stream.Null,
                    Http = new HttpRequestOptions { FollowRedirects = true },
                    TimeProvider = TimeProvider.System,
                    Events = events,
                },
                new RedirectPolicy())
            .AsTask();

    private sealed class Scripted(string location) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) =>
            ValueTask.FromResult(TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 302, RedirectUrl = location } });
    }
}
