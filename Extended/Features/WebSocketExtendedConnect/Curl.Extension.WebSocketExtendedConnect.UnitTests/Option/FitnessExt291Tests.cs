using System.Net;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.WebSocketExtendedConnect.Http2;
using Curl.Extension.WebSocketExtendedConnect.UnitTests.Http3;
using Curl.Http2;
using Curl.Protocol.Abstractions;
using static Curl.Extension.WebSocketExtendedConnect.Http2.ScriptedServerFrames;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extension.WebSocketExtendedConnect.Option;

/// <summary>
/// Fitness finding EXT-291 (BL-7166, ADR-1812): <c>--ws-extended-connect</c> sends the header fields the options ask for,
/// connects through the transfer's proxy, and connects to nothing when it cannot carry an option or use the proxy.
/// </summary>
[TestClass]
public sealed class FitnessExt291Tests
{
    [TestMethod]
    public async Task ExecuteAsync_H2WithRequestOptionsAndAProxy_SendsThemThroughTheProxy()
    {
        ScriptedServerStream server = new(ServerSettings(EnableConnectProtocol), Response("200"), ServerData([], isEndStream: true));
        ScriptedConnector connector = new(ConnectResult.Connected(new StreamConnection(server), null));
        ProxyEndpoint proxy = new(ProxyKind.Http, "proxy", 8080, null);

        TransferResult result = await ExecuteAsync("h2", connector, new TransferContext
        {
            Url = CurlUrl.Parse("ws://example.com/ok"),
            Output = new MemoryStream(),
            Proxy = proxy,
            Credentials = new NetworkCredential("u", "p"),
            Http = new HttpRequestOptions { UserAgent = "ag", CookieStrings = "c=d", Headers = ["X-A: b"], RequestTarget = "/other" },
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(proxy, connector.Targets.Single().Proxy);
        Http2Frame request = (await server.ReadClientFramesAsync()).Single(frame => frame.Type == Http2FrameType.Headers);
        IReadOnlyList<HeaderField> fields = new HpackDecoder().Decode(request.Payload.Span);
        Assert.AreEqual("/other", fields.Single(field => field.Name == ":path").Value);
        CollectionAssert.AreEqual(
            new[] { "authorization: Basic dTpw", "user-agent: ag", "cookie: c=d", "x-a: b" },
            fields.Skip(6).Select(field => $"{field.Name}: {field.Value}").ToArray());
    }

    [TestMethod]
    [DataRow("h2")]
    [DataRow("h3")]
    public async Task ExecuteAsync_AnOptionTheRequestCannotCarry_FailsNamingItWithoutConnecting(string version)
    {
        ScriptedConnector connector = new();

        TransferResult result = await ExecuteAsync(version, connector, new TransferContext { Url = CurlUrl.Parse("wss://example.com/"), Output = Stream.Null, Upload = Stream.Null });

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "--ws-extended-connect cannot send an upload (-T)");
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks4)]
    [DataRow(ProxyKind.Socks5Hostname)]
    public async Task ExecuteAsync_H3WithASocksProxy_FailsWithProxyErrorWithoutConnecting(ProxyKind kind)
    {
        ScriptedConnector connector = new();

        TransferResult result = await ExecuteAsync("h3", connector, SecureContext(kind));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        StringAssert.Contains(result.ErrorMessage, "SOCKS");
        Assert.IsEmpty(connector.Targets);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Http10)]
    [DataRow(ProxyKind.Https)]
    public async Task ExecuteAsync_H3WithAnHttpProxy_ConnectsThroughIt(ProxyKind kind)
    {
        ScriptedConnector connector = new(multiplexed: MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        TransferResult result = await ExecuteAsync("h3", connector, SecureContext(kind));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(kind, connector.Targets.Single().Proxy!.Kind);
    }

    private static TransferContext SecureContext(ProxyKind kind) =>
        new() { Url = CurlUrl.Parse("wss://example.com/"), Output = Stream.Null, Proxy = new ProxyEndpoint(kind, "proxy", 1080, null) };

    private static ValueTask<TransferResult> ExecuteAsync(string version, IConnector connector, TransferContext context) =>
        new ExtendedConnectTransferHook(version, Http3ServerBytes.FixedRandomSource).ExecuteAsync(
            context,
            new TransferHookServices(connector, new NoListener()),
            _ => throw new AssertFailedException("The transfer went on to the next handler."));

    private sealed class NoListener : IConnectionListener
    {
        public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken) => throw new AssertFailedException("The hook listened.");
    }
}
