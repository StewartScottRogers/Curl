using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// An HTTPS proxy that drops a tunnelled <c>rtsp</c> transfer without <c>close_notify</c> ends it with exit 56 and the TLS
/// library's own text, as curl 8.24.0 does (measured, BL-7344).
/// </summary>
[TestClass]
public sealed class RtspMissingCloseNotifyTests
{
    private const string MissingCloseNotify = "Unexpected TLS EOF (missing close_notify)";

    [TestMethod]
    public async Task ExecuteAsync_ProxyDropsTheTlsConnection_ExitsRecvErrorWithTheTlsText()
    {
        var connection = new FailingConnection(readFailure: new MissingCloseNotifyException(MissingCloseNotify));
        var handler = new RtspProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), new RecordingAuthenticator());

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("rtsp://h/x"), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(MissingCloseNotify, result.ErrorMessage);
    }
}
