using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Core;

/// <summary>
/// Pins STD-302 (BL-6434): a hop to another host is handed a proxy that withholds <c>Authorization</c> and
/// <c>Cookie</c> <c>--proxy-header</c> values from its CONNECT, <c>--location-trusted</c> and a hop to the
/// same origin keep them, and a transfer with no proxy stays with none.
/// </summary>
[TestClass]
public sealed class FitnessStd302Tests
{
    private const string Start = "http://127.0.0.1:43080/r";

    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 3128, null);

    [TestMethod]
    public async Task FollowAsync_ToAnotherHost_WithholdsCredentialConnectHeaders()
    {
        Recorder handler = new("http://localhost:43080/x");

        await FollowAsync(handler, false, Proxy);

        Assert.IsTrue(handler.LastProxy!.WithholdsCredentialConnectHeaders);
    }

    [TestMethod]
    public async Task FollowAsync_ToTheSameOrigin_KeepsCredentialConnectHeaders()
    {
        Recorder handler = new("http://127.0.0.1:43080/x");

        await FollowAsync(handler, false, Proxy);

        Assert.IsFalse(handler.LastProxy!.WithholdsCredentialConnectHeaders);
    }

    [TestMethod]
    public async Task FollowAsync_LocationTrusted_KeepsCredentialConnectHeaders()
    {
        Recorder handler = new("http://localhost:43080/x");

        await FollowAsync(handler, true, Proxy);

        Assert.IsFalse(handler.LastProxy!.WithholdsCredentialConnectHeaders);
    }

    [TestMethod]
    public async Task FollowAsync_ToAnotherHostWithoutAProxy_StaysWithoutAProxy()
    {
        Recorder handler = new("http://localhost:43080/x");

        await FollowAsync(handler, false, null);

        Assert.IsNull(handler.LastProxy);
    }

    private static Task<TransferResult> FollowAsync(Recorder handler, bool trusted, ProxyEndpoint? proxy) =>
        new RedirectFollower(new ProtocolDispatcher([handler]))
            .FollowAsync(
                new TransferContext
                {
                    Url = CurlUrl.Parse(Start),
                    Output = Stream.Null,
                    Http = new HttpRequestOptions { FollowRedirects = true, ForwardProxy = proxy },
                    TimeProvider = TimeProvider.System,
                },
                new RedirectPolicy { LocationTrusted = trusted })
            .AsTask();

    /// <summary>Serves http: the first call redirects to <paramref name="location" />, the second answers 200.</summary>
    private sealed class Recorder(string location) : IProtocolHandler
    {
        private int calls;

        public ProxyEndpoint? LastProxy { get; private set; }

        public IReadOnlyCollection<string> SupportedSchemes => ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            LastProxy = context.Http!.ForwardProxy;
            return ValueTask.FromResult(calls++ == 0
                ? TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 302, RedirectUrl = location } }
                : TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 200 } });
        }
    }
}
