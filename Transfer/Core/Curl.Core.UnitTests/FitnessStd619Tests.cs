using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins STD-619 on <see cref="RedirectFollower" /> (BL-7157, ADR-1805): an upload that was read and that curl could not
/// rewind ends a followed redirect with exit 65 and no second request.
/// </summary>
[TestClass]
public sealed class FitnessStd619Tests
{
    [TestMethod]
    [DataRow(301)]
    [DataRow(302)]
    [DataRow(307)]
    [DataRow(308)]
    public async Task FollowAsync_ReadUploadCurlCouldNotRewind_FailsWithExit65AndSendsNothingMore(int status)
    {
        RedirectingHandler handler = new(status, readsUpload: true);

        TransferResult result = await FollowAsync(handler, new PipedInput(canRewindOnceRead: false));

        Assert.AreEqual(CurlExitCode.SendFailRewind, result.ExitCode);
        Assert.AreEqual("seek callback returned error 2", result.ErrorMessage);
        Assert.AreEqual(1, handler.Requests);
    }

    [TestMethod]
    [DataRow(307, true, true, DisplayName = "an upload curl's seek succeeds on is sent on from where it is")]
    [DataRow(307, false, false, DisplayName = "an unread upload needs no rewind")]
    [DataRow(303, false, true, DisplayName = "a 303 drops the upload")]
    public async Task FollowAsync_UploadThatNeedsNoRewindOrCanHaveOne_FollowsTheRedirect(int status, bool canRewindOnceRead, bool readsUpload)
    {
        RedirectingHandler handler = new(status, readsUpload);

        TransferResult result = await FollowAsync(handler, new PipedInput(canRewindOnceRead));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(2, handler.Requests);
    }

    private static ValueTask<TransferResult> FollowAsync(RedirectingHandler handler, Stream upload)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18619/a"),
            Output = Stream.Null,
            Upload = upload,
            Http = new HttpRequestOptions { FollowRedirects = true },
        };
        return new RedirectFollower(new ProtocolDispatcher([handler])).FollowAsync(context, new RedirectPolicy());
    }

    private sealed class RedirectingHandler(int status, bool readsUpload) : IProtocolHandler
    {
        public int Requests { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            Requests++;
            if (readsUpload && context.Upload is { } upload)
            {
                await upload.CopyToAsync(Stream.Null);
            }

            TransferReport report = Requests == 1
                ? new TransferReport { ResponseCode = status, RedirectUrl = "http://127.0.0.1:18619/b" }
                : new TransferReport { ResponseCode = 200 };
            return TransferResult.Success(0) with { Report = report };
        }
    }

    private sealed class PipedInput(bool canRewindOnceRead) : MemoryStream([1, 2, 3]), IRewindableUpload
    {
        public override bool CanSeek => false;

        public bool CanRewind => Position == 0 || canRewindOnceRead;
    }
}
