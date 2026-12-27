using Curl.Core.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins where <see cref="RedirectFollower" /> writes a failed upload rewind's <c>-v</c> lines: before
/// <c>Issue another request to this URL</c>, and ahead of a refusal of the target that comes after that
/// line, as curl 8.24.0 does with <c>-L -T .</c> against a 307 (measured, BL-7245).
/// </summary>
[TestClass]
public sealed class RedirectFollowerUploadRewindOrderTests
{
    private const string Start = "http://127.0.0.1:18321/s";

    private const string SeekFailed = "seek callback returned error 2";

    private readonly RecordingTransferEvents events = new();

    [TestMethod]
    [DataRow("http://127.0.0.1:18321/end", false)]
    [DataRow("http://u@127.0.0.1:18321/x", true)]
    public async Task FollowAsync_UploadRewindFails_ReportsTheRewindBeforeTheIssueLine(string target, bool disallowsUserInUrl)
    {
        TransferResult result = await FollowAsync(target, new RedirectPolicy { DisallowsUserInUrl = disallowsUserInUrl });

        Assert.AreEqual(CurlExitCode.SendFailRewind, result.ExitCode);
        Assert.AreEqual(SeekFailed, result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { SeekFailed, IUploadRewinder.ReaderRewindFailedLine, RedirectFollower.IssueAnotherRequestMessagePrefix + target + "'" },
            events.Infos);
    }

    [TestMethod]
    public async Task FollowAsync_MaxRedirsRefusal_RewindsNothing()
    {
        TransferResult result = await FollowAsync("http://127.0.0.1:18321/end", new RedirectPolicy { MaxRedirects = 0 });

        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
        CollectionAssert.DoesNotContain(events.Infos, SeekFailed);
    }

    private Task<TransferResult> FollowAsync(string target, RedirectPolicy policy) =>
        new RedirectFollower(new ProtocolDispatcher([new RedirectingHandler(target)]))
            .FollowAsync(
                new TransferContext
                {
                    Url = CurlUrl.Parse(Start),
                    Output = Stream.Null,
                    Upload = new UnrewindableUpload(),
                    Http = new HttpRequestOptions { FollowRedirects = true },
                    TimeProvider = TimeProvider.System,
                    Events = events,
                },
                policy)
            .AsTask();

    /// <summary>A read upload whose seek callback fails, as standard input's does.</summary>
    private sealed class UnrewindableUpload : MemoryStream, IUploadRewinder
    {
        public override bool CanSeek => false;

        public bool HasBeenRead => true;

        public string? RewindToStart() => SeekFailed;
    }

    private sealed class RedirectingHandler(string target) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) =>
            ValueTask.FromResult(TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 307, RedirectUrl = target } });
    }
}
