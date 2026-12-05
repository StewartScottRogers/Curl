using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins STD-247 (BL-6207): a redirect to another host or port drops an <c>Authorization</c> or
/// <c>Cookie</c> <c>--proxy-header</c> value as it does an <c>-H</c> one, and
/// <c>--location-trusted</c> keeps both.
/// </summary>
[TestClass]
public sealed class RedirectFollowerProxyHeaderTests
{
    private const string Start = "http://127.0.0.1:43080/r";

    [TestMethod]
    [DataRow("http://localhost:43080/x", DisplayName = "Another host")]
    [DataRow("http://127.0.0.1:43081/x", DisplayName = "Another port")]
    public async Task FollowAsync_ToAnotherOrigin_DropsCredentialProxyHeaders(string location)
    {
        ScriptedHandler handler = new(Response(302, location), Response(200));

        await FollowAsync(handler, false);

        CollectionAssert.AreEqual(new[] { "X-Proxy: 1" }, handler.LastHttp!.ProxyHeaders.ToArray());
    }

    [TestMethod]
    public async Task FollowAsync_ToTheSameOrigin_KeepsTheProxyHeaders()
    {
        ScriptedHandler handler = new(Response(302, "http://127.0.0.1:43080/x"), Response(200));

        await FollowAsync(handler, false);

        Assert.AreEqual(3, handler.LastHttp!.ProxyHeaders.Count);
    }

    [TestMethod]
    public async Task FollowAsync_LocationTrusted_KeepsTheProxyHeaders()
    {
        ScriptedHandler handler = new(Response(302, "http://localhost:43080/x"), Response(200));

        await FollowAsync(handler, true);

        Assert.AreEqual(3, handler.LastHttp!.ProxyHeaders.Count);
    }

    private static Task<TransferResult> FollowAsync(ScriptedHandler handler, bool trusted) =>
        new RedirectFollower(new ProtocolDispatcher([handler]))
            .FollowAsync(
                new TransferContext
                {
                    Url = CurlUrl.Parse(Start),
                    Output = Stream.Null,
                    Http = new HttpRequestOptions
                    {
                        FollowRedirects = true,
                        ProxyHeaders = ["Authorization: Bearer SECRET", "cookie : sid=SECRET", "X-Proxy: 1"],
                    },
                    TimeProvider = TimeProvider.System,
                },
                new RedirectPolicy { LocationTrusted = trusted })
            .AsTask();

    private static TransferResult Response(int status, string? location = null) =>
        TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = status, RedirectUrl = location } };

    /// <summary>Serves http, answering each call with the next scripted result.</summary>
    private sealed class ScriptedHandler(params TransferResult[] script) : IProtocolHandler
    {
        private int calls;

        public HttpRequestOptions? LastHttp { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            LastHttp = context.Http;
            return ValueTask.FromResult(script[calls++]);
        }
    }
}
