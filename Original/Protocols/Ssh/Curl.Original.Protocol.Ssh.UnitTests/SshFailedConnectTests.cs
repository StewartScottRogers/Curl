using System.Text;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Ssh;

/// <summary>
/// Pins how an <c>sftp</c> or <c>scp</c> transfer whose connect fails ends (BL-7546), measured with curl 8.24.0 on
/// Windows and Linux: <c>-v</c> shows <c>closing connection #N</c> last, and under <c>-f</c>, not
/// <c>--fail-with-body</c>, a proxy's refusal of the CONNECT is exit 22.
/// </summary>
[TestClass]
public sealed class SshFailedConnectTests
{
    private const string Refused = "CONNECT tunnel failed, response 403";

    [TestMethod]
    [DataRow("sftp")]
    [DataRow("scp")]
    public async Task ExecuteAsync_ConnectIsRefused_EndsWithTheClosingLine(string scheme)
    {
        FailingConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "Failed to connect", timings: null, connectionNumber: 3));
        InformationRecorder events = new();

        TransferResult result = await ExecuteAsync(connector, scheme, http: null, events);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to connect", result.ErrorMessage);
        Assert.AreEqual("closing connection #3", events.Lines[^1]);
        Assert.IsFalse(connector.Target!.FailsOnHttpErrorStatus);
    }

    [TestMethod]
    [DataRow(HttpFailMode.Fail, 403, false, CurlExitCode.HttpReturnedError, "The requested URL returned error: 403")]
    [DataRow(HttpFailMode.Fail, 407, true, CurlExitCode.HttpReturnedError, "HTTP response code said error")]
    [DataRow(HttpFailMode.Fail, 302, false, CurlExitCode.CouldntConnect, Refused)]
    [DataRow(HttpFailMode.FailWithBody, 403, false, CurlExitCode.CouldntConnect, Refused)]
    [DataRow(HttpFailMode.None, 403, false, CurlExitCode.CouldntConnect, Refused)]
    public async Task ExecuteAsync_ProxyRefusesTheConnect_EndsAsCurlDoes(
        HttpFailMode fail, int status, bool isAuthenticationProblem, CurlExitCode expectedExitCode, string expectedMessage)
    {
        FailingConnector connector = new(
            ConnectResult.Failed(CurlExitCode.CouldntConnect, Refused, null, 0, status).WithProxyAuthenticationProblem(isAuthenticationProblem));
        InformationRecorder events = new();

        TransferResult result = await ExecuteAsync(connector, "sftp", new HttpRequestOptions { Fail = fail }, events);

        Assert.AreEqual(expectedExitCode, result.ExitCode);
        Assert.AreEqual(expectedMessage, result.ErrorMessage);
        Assert.AreEqual("closing connection #0", events.Lines[^1]);
        Assert.AreEqual(fail == HttpFailMode.Fail, connector.Target!.FailsOnHttpErrorStatus);
    }

    private static async Task<TransferResult> ExecuteAsync(IConnector connector, string scheme, HttpRequestOptions? http, ITransferEvents events)
    {
        SshProtocolHandler handler = new(
            connector, new InMemoryKeyFileSystem(new Dictionary<string, string>()), SshAlgorithmPreferences.OpenSslReference, Encoding.UTF8);
        return await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse($"{scheme}://files.example/f"),
            Output = new MemoryStream(),
            Http = http,
            Events = events,
        });
    }

    private sealed class FailingConnector(ConnectResult failure) : IConnector
    {
        public ConnectTarget? Target { get; private set; }

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Target = target;
            return ValueTask.FromResult(failure);
        }
    }

    private sealed class InformationRecorder : ITransferEvents
    {
        public List<string> Lines { get; } = [];

        public void ReportInfo(string text) => Lines.Add(text);

        public void ReportConnectionOpened(ConnectionOpenedEvent opened)
        {
        }

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }
}
