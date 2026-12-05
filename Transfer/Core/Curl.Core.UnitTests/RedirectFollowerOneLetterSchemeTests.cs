using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins STD-261 (BL-6221): a redirect target of one letter and a colon (<c>X:/y</c>, <c>c:/win/x</c>,
/// <c>X:y</c>) names an unknown scheme on every platform, so <see cref="RedirectFollower" /> refuses it
/// with exit 1, as curl 8.23.0 does on Windows (Schannel build, measured with Record-CurlExchange.ps1)
/// and on Linux, rather than reading it as a drive prefix and failing to parse it with exit 3.
/// </summary>
[TestClass]
public sealed class RedirectFollowerOneLetterSchemeTests
{
    [TestMethod]
    [DataRow("X:/y", true)]
    [DataRow("X:/y", false)]
    [DataRow("c:/win/x", true)]
    [DataRow("c:/win/x", false)]
    [DataRow("X:y", true)]
    [DataRow("X:y", false)]
    public async Task FollowAsync_OneLetterSchemeTarget_Exits1AndSendsNoSecondRequest(string target, bool runsOnWindows)
    {
        // curl 8.23.0 -sS -L, Location: X:/y -> "curl: (1) The redirect target URL could not be
        // parsed: Unsupported URL scheme", exit 1 (BL-6221 Notes).
        ScriptedHandler handler = new(Response(302, target), Response(200));

        TransferResult result = await new RedirectFollower(new ProtocolDispatcher([handler]), runsOnWindows: runsOnWindows)
            .FollowAsync(
                new TransferContext
                {
                    Url = CurlUrl.Parse("http://127.0.0.1:20200/start"),
                    Output = Stream.Null,
                    Http = new HttpRequestOptions { FollowRedirects = true },
                    TimeProvider = TimeProvider.System,
                },
                new RedirectPolicy())
            .AsTask();

        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual("The redirect target URL could not be parsed: Unsupported URL scheme", result.ErrorMessage);
        Assert.AreEqual(1, handler.Calls);
    }

    private static TransferResult Response(int status, string? location = null) =>
        TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = status, RedirectUrl = location } };

    /// <summary>Serves http, answering each call with the next scripted result.</summary>
    private sealed class ScriptedHandler(params TransferResult[] script) : IProtocolHandler
    {
        public int Calls { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) =>
            ValueTask.FromResult(script[Calls++]);
    }
}
