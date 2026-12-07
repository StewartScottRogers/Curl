using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins STD-348 (BL-6503): an absolute <c>Location</c> whose host holds a header byte from 0x80 that
/// is not part of valid UTF-8 (<c>caf\xE9.localhost</c>) is refused with exit 3 and
/// <c>URL using bad/illegal format or missing URL</c> and nothing is sent, as curl 8.23.0 does
/// (measured); a host that is valid UTF-8 bytes, or a non-ASCII path, still follows.
/// </summary>
[TestClass]
public sealed class FitnessStd348Tests
{
    private const string Start = "http://127.0.0.1:18868/a/";

    private const string MalformatText = "URL using bad/illegal format or missing URL";

    [TestMethod]
    [DataRow("http://café.localhost:18869/")]
    [DataRow("http://cafÿ.localhost:18869/")]
    [DataRow("http://cafÃ.localhost:18869/")]
    [DataRow("http://user@café.localhost:18869/")]
    public async Task FollowAsync_LocationHostWithAByteThatIsNotUtf8_Exits3AndSendsNothing(string location)
    {
        ScriptedHandler handler = new(Response(302, HeaderByteText.Mark(location)), Response(200));

        TransferResult result = await FollowAsync(handler);

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual(MalformatText, result.ErrorMessage);
        Assert.AreEqual(1, handler.Calls);
    }

    [TestMethod]
    public async Task FollowAsync_LocationHostThatIsValidUtf8Bytes_IsFollowed()
    {
        ScriptedHandler handler = new(Response(302, HeaderByteText.Mark("http://bÃ¼cher.localhost:18869/")), Response(200));

        TransferResult result = await FollowAsync(handler);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("xn--bcher-kva.localhost", handler.LastUrl!.IdnHost);
    }

    [TestMethod]
    public async Task FollowAsync_LocationWithANonUtf8ByteOnlyInItsPathOrUserInformation_IsFollowed()
    {
        ScriptedHandler handler = new(Response(302, HeaderByteText.Mark("http://café@x.localhost:18869/pé")), Response(200));

        TransferResult result = await FollowAsync(handler);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("x.localhost", handler.LastUrl!.IdnHost);
    }

    [TestMethod]
    public async Task FollowAsync_LocationHostWithACharacterAboveLatin1_IsFollowed()
    {
        ScriptedHandler handler = new(Response(302, HeaderByteText.Mark("http://€.localhost:18869/é")), Response(200));

        TransferResult result = await FollowAsync(handler);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("xn--lzg.localhost", handler.LastUrl!.IdnHost);
    }

    [TestMethod]
    public async Task FollowAsync_MarkedLocationWithNoAuthority_ReportsItsParseFailure()
    {
        ScriptedHandler handler = new(Response(302, HeaderByteText.Mark("file:é")), Response(200));

        TransferResult result = await FollowAsync(handler);

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "The redirect target URL could not be parsed: ", StringComparison.Ordinal);
        Assert.AreEqual(1, handler.Calls);
    }

    [TestMethod]
    public async Task FollowAsync_LocationHostEscapedAsANonUtf8Byte_Exits3WithTheSameText()
    {
        ScriptedHandler handler = new(Response(302, "http://b%FCcher.localhost:18869/"), Response(200));

        TransferResult result = await FollowAsync(handler);

        Assert.AreEqual(CurlExitCode.UrlMalformat, result.ExitCode);
        Assert.AreEqual(MalformatText, result.ErrorMessage);
        Assert.AreEqual(1, handler.Calls);
    }

    [TestMethod]
    public async Task FollowAsync_UnmarkedLocationHostTypedAsText_IsFollowed()
    {
        ScriptedHandler handler = new(Response(302, "http://bücher.localhost:18869/"), Response(200));

        TransferResult result = await FollowAsync(handler);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    private static Task<TransferResult> FollowAsync(ScriptedHandler handler) =>
        new RedirectFollower(new ProtocolDispatcher([handler]))
            .FollowAsync(
                new TransferContext
                {
                    Url = CurlUrl.Parse(Start),
                    Output = Stream.Null,
                    Http = new HttpRequestOptions { FollowRedirects = true },
                    TimeProvider = TimeProvider.System,
                },
                new RedirectPolicy())
            .AsTask();

    private static TransferResult Response(int status, string? location = null) =>
        TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = status, RedirectUrl = location } };

    /// <summary>Serves http, answering each call with the next scripted result.</summary>
    private sealed class ScriptedHandler(params TransferResult[] script) : IProtocolHandler
    {
        public int Calls { get; private set; }

        public CurlUrl? LastUrl { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            LastUrl = context.Url;
            return ValueTask.FromResult(script[Calls++]);
        }
    }
}
