using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// A failed CONNECT ends the transfer with the connector's own exit code and message: the connector decides between
/// exit 22 under <c>-f</c> and a broken reply's own code (STD-227, BL-7588, ADR-2035).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow(403, CurlExitCode.HttpReturnedError, "The requested URL returned error: 403")]
    [DataRow(407, CurlExitCode.HttpReturnedError, "HTTP response code said error")]
    [DataRow(403, CurlExitCode.RecvError, "Proxy CONNECT aborted")]
    [DataRow(407, CurlExitCode.WeirdServerReply, "NUL byte in header")]
    public async Task ExecuteAsync_FailAndTheConnectorFailsTheConnect_PassesItsFailureOn(int status, CurlExitCode exitCode, string message)
    {
        QueueConnector connector = new(ConnectResult.Failed(exitCode, message, null, 0, status));
        TransferContext context = ProgressContext("https://example.com/", new RecordingTransferProgress(), new HttpRequestOptions { Fail = HttpFailMode.Fail });

        TransferResult result = await Handler(connector).ExecuteAsync(context);

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(status, result.Report!.ProxyConnectResponseCode);
    }

    [TestMethod]
    [DataRow(HttpFailMode.Fail, true, DisplayName = "-f")]
    [DataRow(HttpFailMode.FailWithBody, false, DisplayName = "--fail-with-body")]
    [DataRow(HttpFailMode.None, false, DisplayName = "neither")]
    public async Task ExecuteAsync_FailMode_TellsTheConnectorWhetherAnErrorStatusFails(HttpFailMode mode, bool expected)
    {
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403", null, 0, 403));
        TransferContext context = ProgressContext("https://example.com/", new RecordingTransferProgress(), new HttpRequestOptions { Fail = mode });

        await Handler(connector).ExecuteAsync(context);

        Assert.AreEqual(expected, connector.Targets.Single().FailsOnHttpErrorStatus);
    }
}
