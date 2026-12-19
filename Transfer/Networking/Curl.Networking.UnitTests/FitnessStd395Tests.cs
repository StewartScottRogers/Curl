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

    [TestMethod]
    public async Task ConnectAsync_AfterAnUnanswered407WithABodyThatKeepsArriving_EndsWithTheCancellation()
    {
        // curl 8.24.0 reads the unanswered 407's body under the transfer's timeout (upstream test5032).
        var reply = "HTTP/1.1 407 P\r\nProxy-Authenticate: Basic realm=\"p\"\r\nContent-Length: 1000000000\r\n\r\nabc";
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, new ScriptedConnection(Encoding.Latin1.GetBytes(reply)) { ExceptionAfterScript = new OperationCanceledException() });
        var target = AuthenticatingTarget with { Proxy = new ProxyEndpoint(ProxyKind.Http, "localhost", 18602, null) };

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await ConnectLoggedAsync(connector, target));
    }

    [TestMethod]
    public async Task ConnectAsync_AfterAnUnanswered407WithABodyThatKeepsArriving_CarriesTheRefusalOnTheCancellation()
    {
        // STD-475: curl -m 2 without -U still reports %{http_connect} 407 and counts the connection when the body outlasts -m.
        var reply = "HTTP/1.1 407 P\r\nProxy-Authenticate: Basic realm=\"p\"\r\nContent-Length: 1000000000\r\n\r\nabc";
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, new ScriptedConnection(Encoding.Latin1.GetBytes(reply)) { ExceptionAfterScript = new OperationCanceledException() });
        var target = AuthenticatingTarget with { Proxy = new ProxyEndpoint(ProxyKind.Http, "localhost", 18602, null) };

        var exception = await Assert.ThrowsAsync<OperationCanceledException>(async () => await ConnectLoggedAsync(connector, target));

        var carried = ConnectResult.CarriedBy(exception);
        Assert.AreEqual(407, carried?.ProxyConnectResponseCode);
        Assert.IsTrue(carried?.IsTcpConnectedBeforeFailure);
    }

    [TestMethod]
    public async Task ConnectAsync_AfterA407RefusingTheCredentialWithABodyThatKeepsArriving_GivesUpAtOnce()
    {
        // STD-475: a CONNECT that sent -U credentials does not read the refusal's body; curl exits 7 at once.
        var reply = "HTTP/1.1 407 P\r\nProxy-Authenticate: Basic realm=\"p\"\r\nContent-Length: 1000000000\r\n\r\nabc";
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, new ScriptedConnection(Encoding.Latin1.GetBytes(reply)) { ExceptionAfterScript = new OperationCanceledException() });

        var result = await ConnectLoggedAsync(connector, AuthenticatingTarget);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(407, result.ProxyConnectResponseCode);
        Assert.AreEqual("CONNECT tunnel failed, response 407", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_AfterAnUnanswered407WithABodyCutShort_FailsAsAnAbortedConnect()
    {
        var reply = "HTTP/1.1 407 P\r\nProxy-Authenticate: Basic realm=\"p\"\r\nContent-Length: 30\r\n\r\nabc";
        var (connector, _) = CreateAuthenticatingConnector(HttpAuthSchemes.Basic, new ScriptedConnection(Encoding.Latin1.GetBytes(reply)));
        var target = AuthenticatingTarget with { Proxy = new ProxyEndpoint(ProxyKind.Http, "localhost", 18602, null) };

        var result = await ConnectLoggedAsync(connector, target);

        // STD-476: curl 8.24.0 measured exit 56 "Proxy CONNECT aborted", [000 407 1 56].
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Proxy CONNECT aborted", result.ErrorMessage);
        Assert.AreEqual(407, result.ProxyConnectResponseCode);
        Assert.IsTrue(result.IsTcpConnectedBeforeFailure);
    }
}
