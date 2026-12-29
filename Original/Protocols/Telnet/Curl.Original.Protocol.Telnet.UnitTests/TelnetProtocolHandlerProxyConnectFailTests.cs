using Curl.Original.Protocol.Telnet.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Telnet;

/// <summary>
/// Pins curl 8.22.0 when a proxy refuses the CONNECT of a <c>telnet -p</c> tunnel (BL-6089):
/// <c>-f</c> ends exit 22, without it the connector's exit 7 stands, and both close the
/// connection. Recorded with <c>Record-CurlExchange.ps1 -CurlArgs
/// -sS,-v,-f,-p,-x,http://127.0.0.1:P,telnet://example.test:23</c> and a <c>403</c> or
/// <c>407</c> reply. The connector decides
/// between exit 22 and a broken reply's own code; the handler passes it on (BL-7588, ADR-2035).
/// </summary>
[TestClass]
public sealed class TelnetProtocolHandlerProxyConnectFailTests
{
    private const string Url = "telnet://example.test:23";

    [TestMethod]
    [DataRow(HttpFailMode.Fail, 403, CurlExitCode.HttpReturnedError, "The requested URL returned error: 403")]
    [DataRow(HttpFailMode.Fail, 407, CurlExitCode.HttpReturnedError, "HTTP response code said error")]
    [DataRow(HttpFailMode.Fail, 403, CurlExitCode.RecvError, "Proxy CONNECT aborted")]
    [DataRow(HttpFailMode.Fail, 407, CurlExitCode.WeirdServerReply, "NUL byte in header")]
    [DataRow(HttpFailMode.Fail, 302, CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 302")]
    [DataRow(HttpFailMode.FailWithBody, 403, CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403")]
    [DataRow(HttpFailMode.None, 403, CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403")]
    public async Task ExecuteAsync_ConnectorFailsTheConnect_PassesItsFailureOnAndClosesTheConnection(
        HttpFailMode fail, int status, CurlExitCode expectedExitCode, string expectedMessage)
    {
        var events = new TranscriptTransferEvents();
        var connector = new RecordingConnector(FailedConnect(status, expectedExitCode, expectedMessage));

        TransferResult result = await new TelnetProtocolHandler(connector).ExecuteAsync(ContextOf(new HttpRequestOptions { Fail = fail }, events));

        Assert.AreEqual(TransferResult.Failure(expectedExitCode, expectedMessage), result);
        Assert.AreEqual("* closing connection #0", events.Transcript.Single());
        Assert.AreEqual(fail == HttpFailMode.Fail, connector.Targets.Single().FailsOnHttpErrorStatus);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoHttpOptionsAndTheProxyRefusesTheConnect_KeepsTheConnectorsExitCode()
    {
        var connector = new RecordingConnector(FailedConnect(403, CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403"));

        TransferResult result = await new TelnetProtocolHandler(connector).ExecuteAsync(ContextOf(null, new TranscriptTransferEvents()));

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403"), result);
        Assert.IsFalse(connector.Targets.Single().FailsOnHttpErrorStatus);
    }

    private static ConnectResult FailedConnect(int status, CurlExitCode exitCode, string message) =>
        ConnectResult.Failed(exitCode, message, null, 0, status);

    private static TransferContext ContextOf(HttpRequestOptions? http, ITransferEvents events) => new()
    {
        Url = CurlUrl.Parse(Url),
        Output = new MemoryStream(),
        Events = events,
        Http = http,
    };
}
