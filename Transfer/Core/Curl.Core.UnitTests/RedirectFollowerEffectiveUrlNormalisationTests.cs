using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// STD-559 (BL-7046): <c>%{url_effective}</c> after a followed redirect is the target as curl 8.24.0 rebuilds it
/// from its parsed parts - scheme in lower case, dot segments gone, port in decimal and escapes in upper case -
/// and the next request carries the upper-case escapes too.
/// </summary>
[TestClass]
public sealed class RedirectFollowerEffectiveUrlNormalisationTests
{
    private const string Start = "http://127.0.0.1:18761/d/p";

    [TestMethod]
    [DataRow("HTTP://127.0.0.1:1/a/../b?x y", "http://127.0.0.1:1/b?x+y")]
    [DataRow("http://127.0.0.1:01/x", "http://127.0.0.1:1/x")]
    [DataRow("http://127.0.0.1:1/%7ea/./b", "http://127.0.0.1:1/%7Ea/b")]
    [DataRow("HtTp://ExAmPle.invalid:80/%2e%2E/x#F g", "http://ExAmPle.invalid:80/x#F%20g")]
    [DataRow("http://127.1:1/x", "http://127.0.0.1:1/x")]
    [DataRow("http://127.0.0.1:1", "http://127.0.0.1:1/")]
    [DataRow("http://127.0.0.1:1?q", "http://127.0.0.1:1/?q")]
    [DataRow("http://127.0.0.1:1/x?a=%3d#%3f", "http://127.0.0.1:1/x?a=%3D#%3F")]
    [DataRow("http://[0:0::1]:1/x", "http://[::1]:1/x")]
    [DataRow("http://127.0.0.1:1/%zz%4", "http://127.0.0.1:1/%zz%4")]
    public async Task FollowAsync_FollowedTarget_MakesTheEffectiveUrlCurlPrints(string location, string expected)
    {
        ScriptedHandler handler = new(Response(302, location), Response(200));

        TransferResult result = await FollowAsync(handler);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(expected, result.Report!.EffectiveUrl);
    }

    [TestMethod]
    public async Task FollowAsync_TargetWithLowerCaseEscapes_RequestsThemInUpperCase()
    {
        ScriptedHandler handler = new(Response(302, "http://127.0.0.1:18761/%7ea?q=%3d"), Response(200));

        await FollowAsync(handler);

        Assert.AreEqual("/%7Ea", handler.LastUrl!.AbsolutePath);
        Assert.AreEqual("q=%3D", handler.LastUrl.Query);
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
        private int calls;

        public CurlUrl? LastUrl { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            LastUrl = context.Url;
            return ValueTask.FromResult(script[calls++]);
        }
    }
}
