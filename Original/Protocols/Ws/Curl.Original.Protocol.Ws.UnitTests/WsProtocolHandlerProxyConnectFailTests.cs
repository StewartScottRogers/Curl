using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins curl 8.22.0 when a proxy refuses the CONNECT of a <c>ws -p</c> tunnel (BL-6086):
/// <c>-f</c> ends exit 22, without it the connector's exit 7 stands, and either way the
/// connection is closed. Recorded with
/// <c>Record-CurlExchange.ps1 -CurlArgs -sS,-v,-p,-x,http://127.0.0.1:P,-f,ws://example.test/x</c>
/// and a <c>302</c>, <c>403</c> or <c>407</c> reply. The connector decides
/// between exit 22 and a broken reply's own code; the handler passes it on (BL-7588, ADR-2035).
/// </summary>
[TestClass]
public sealed class WsProtocolHandlerProxyConnectFailTests
{
    public TestContext TestContext { get; set; } = null!;

    private const string Refused = "CONNECT tunnel failed, response 403";

    [TestMethod]
    [DataRow(HttpFailMode.Fail, 403, CurlExitCode.HttpReturnedError, "The requested URL returned error: 403")]
    [DataRow(HttpFailMode.Fail, 407, CurlExitCode.HttpReturnedError, "HTTP response code said error")]
    [DataRow(HttpFailMode.Fail, 403, CurlExitCode.RecvError, "Proxy CONNECT aborted")]
    [DataRow(HttpFailMode.Fail, 407, CurlExitCode.WeirdServerReply, "NUL byte in header")]
    [DataRow(HttpFailMode.Fail, 302, CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 302")]
    [DataRow(HttpFailMode.FailWithBody, 403, CurlExitCode.CouldntConnect, Refused)]
    [DataRow(HttpFailMode.None, 403, CurlExitCode.CouldntConnect, Refused)]
    public async Task ExecuteAsync_ConnectorFailsTheConnect_PassesItsFailureOnAndClosesTheConnection(
        HttpFailMode fail, int status, CurlExitCode expectedExitCode, string expectedMessage)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var events = new RecordingTransferEvents();
        var connector = new RecordingConnector(FailedConnect(status, expectedExitCode, expectedMessage));
        diagnostics.Arrange("fail mode", fail);
        diagnostics.Arrange("CONNECT status", status);

        TransferResult result = await HandlerOver(connector).ExecuteAsync(ContextOf(new HttpRequestOptions { Fail = fail }, events));
        diagnostics.Act("result", result);

        diagnostics.Assert("result", TransferResult.Failure(expectedExitCode, expectedMessage), result);
        Assert.AreEqual(TransferResult.Failure(expectedExitCode, expectedMessage), result);
        CollectionAssert.AreEqual(new[] { "closing connection #0" }, events.Info);
        Assert.AreEqual(fail == HttpFailMode.Fail, connector.Targets.Single().FailsOnHttpErrorStatus);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoHttpOptionsAndTheProxyRefusesTheConnect_KeepsTheConnectorsExitCode()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var connector = new RecordingConnector(FailedConnect(403, CurlExitCode.CouldntConnect, Refused));
        diagnostics.Arrange("HTTP options", null);

        TransferResult result = await HandlerOver(connector).ExecuteAsync(ContextOf(null, new RecordingTransferEvents()));
        diagnostics.Act("result", result);

        diagnostics.Assert("result", TransferResult.Failure(CurlExitCode.CouldntConnect, Refused), result);
        Assert.AreEqual(TransferResult.Failure(CurlExitCode.CouldntConnect, Refused), result);
        Assert.IsFalse(connector.Targets.Single().FailsOnHttpErrorStatus);
    }

    private static WsProtocolHandler HandlerOver(IConnector connector) =>
        new(connector, new RecordingAuthenticator(), new FixedRandomSource());

    private static ConnectResult FailedConnect(int status, CurlExitCode exitCode, string message) =>
        ConnectResult.Failed(exitCode, message, null, 0, status);

    private static TransferContext ContextOf(HttpRequestOptions? http, ITransferEvents events) =>
        new()
        {
            Url = CurlUrl.Parse("ws://example.test/x"),
            Output = new MemoryStream(),
            Events = events,
            Http = http,
        };
}
