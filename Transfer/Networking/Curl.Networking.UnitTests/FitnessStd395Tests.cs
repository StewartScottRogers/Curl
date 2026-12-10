using System.Text;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-395: a <c>407</c> nothing answers (no credential) still has its <c>Content-Length</c> body
/// ignored, and curl 8.23.0's <c>-v</c> says <c>Ignore 3 bytes of response-body</c> before the
/// tunnel fails, whether the proxy closes or keeps the connection open.
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    [DataRow("", DisplayName = "keep-alive")]
    [DataRow("Connection: close\r\n", DisplayName = "closing")]
    public async Task ConnectAsync_AfterAnUnanswered407WithABody_SaysItIgnoresTheBodyBeforeFailing(string connectionHeader)
    {
        var events = new RecordingTransferEvents();
        var reply = $"HTTP/1.1 407 P\r\nProxy-Authenticate: Basic realm=\"p\"\r\n{connectionHeader}Content-Length: 3\r\n\r\nabc";
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, new ScriptedConnection(Encoding.Latin1.GetBytes(reply)));
        var target = AuthenticatingTarget with { Events = events, Proxy = new ProxyEndpoint(ProxyKind.Http, "localhost", 18602, null) };

        var result = await ConnectLoggedAsync(connector, target);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        var ignored = events.Transcript.IndexOf("* Ignore 3 bytes of response-body");
        Assert.IsGreaterThan(-1, ignored);
        Assert.AreEqual("CONNECT tunnel failed, response 407", result.ErrorMessage);
    }
}



