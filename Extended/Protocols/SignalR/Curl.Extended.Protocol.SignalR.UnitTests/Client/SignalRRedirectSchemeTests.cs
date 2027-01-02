using System.Text;
using Curl.Extended.Protocol.SignalR.Transport;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Extended.Protocol.SignalR.Client;

/// <summary>Checks that <c>--ssl-reqd</c> and <c>--proto-redir</c> bound where a negotiate response may redirect to (EXT-360).</summary>
[TestClass]
public sealed class SignalRRedirectSchemeTests
{
    private static readonly HashSet<string> HttpsOnly = ["https"];

    [TestMethod]
    public async Task ExecuteAsync_SslReqdAndARedirectToHttp_FailsWithExit64BeforeConnectingThere()
    {
        ScriptedConnector connector = new(RedirectTo("http://other.example:81/hub"), Negotiated());

        TransferResult result = await RunAsync(connector, TransportSecurityLevel.Required, null);

        Assert.AreEqual(CurlExitCode.UseSslFailed, result.ExitCode);
        Assert.AreEqual("Requested SSL level failed: other.example:81 is not TLS, which --ssl-reqd requires", result.ErrorMessage);
        Assert.HasCount(1, connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProtoRedirHttpsOnlyAndARedirectToHttp_FailsWithExit1BeforeConnectingThere()
    {
        ScriptedConnector connector = new(RedirectTo("http://other.example:81/hub"), Negotiated());

        TransferResult result = await RunAsync(connector, TransportSecurityLevel.None, new HttpRequestOptions { AllowedRedirectSchemes = HttpsOnly });

        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual("SignalR: Protocol \"http\" is disabled (in redirect)", result.ErrorMessage);
        Assert.HasCount(1, connector.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_BothOptionsAndARedirectToHttps_FollowsItOverTls()
    {
        ScriptedConnector connector = new(RedirectTo("https://other.example/hub"), Negotiated(), NoServer());

        TransferResult result = await RunAsync(connector, TransportSecurityLevel.Required, new HttpRequestOptions { AllowedRedirectSchemes = HttpsOnly });

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.HasCount(3, connector.Targets);
        Assert.IsTrue(connector.Targets.All(static target => target.UseTls));
    }

    [TestMethod]
    public async Task ExecuteAsync_NeitherOptionAndARedirectToHttp_FollowsIt()
    {
        ScriptedConnector connector = new(RedirectTo("http://other.example/hub"), Negotiated(), NoServer());

        TransferResult result = await RunAsync(connector, TransportSecurityLevel.None, null);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.HasCount(3, connector.Targets);
    }

    private static async Task<TransferResult> RunAsync(IConnector connector, TransportSecurityLevel sslLevel, HttpRequestOptions? http) =>
        await new SignalRProtocolHandler(connector, new RepeatingRandomSource(0)).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("signalrs://hub.example/hub"),
            Output = new MemoryStream(),
            PostData = Encoding.ASCII.GetBytes("{\"type\":1,\"target\":\"Echo\",\"arguments\":[\"SECRETDATA\"]}"),
            SslLevel = sslLevel,
            Http = http,
        });

    private static ConnectResult RedirectTo(string url) =>
        Reply($"{{\"negotiateVersion\":1,\"url\":\"{url}\",\"accessToken\":\"SRVTOKEN\"}}");

    private static ConnectResult Negotiated() =>
        Reply("{\"connectionToken\":\"tok\",\"connectionId\":\"cid\",\"negotiateVersion\":1,\"availableTransports\":[{\"transport\":\"WebSockets\",\"transferFormats\":[\"Text\"]}]}");

    private static ConnectResult NoServer() => ConnectResult.Failed(CurlExitCode.CouldntConnect, "no server");

    private static ConnectResult Reply(string body) =>
        ConnectResult.Connected(ScriptedConnection.FromText($"HTTP/1.1 200 OK\r\nContent-Length: {body.Length}\r\n\r\n{body}"));
}
