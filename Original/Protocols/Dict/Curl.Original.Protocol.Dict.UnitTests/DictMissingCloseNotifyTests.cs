using System.Text;
using Curl.Original.Protocol.Dict.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Dict;

/// <summary>
/// An HTTPS proxy that drops a tunnelled <c>dict</c> transfer without <c>close_notify</c> ends it with exit 56 and the TLS
/// library's own text, after the bytes already received, as curl 8.24.0 does (measured, BL-7344).
/// </summary>
[TestClass]
public sealed class DictMissingCloseNotifyTests
{
    private const string MissingCloseNotify = "Unexpected TLS EOF (missing close_notify)";

    [TestMethod]
    public async Task ExecuteAsync_ProxyDropsTheTlsConnection_ExitsRecvErrorWithTheTlsTextAndReportsIt()
    {
        var events = new TranscriptTransferEvents();
        var output = new MemoryStream();
        var connection = new FailingConnection(null, new MissingCloseNotifyException(MissingCloseNotify), "220 ok\r\n"u8.ToArray());
        var handler = new DictProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, null, connectionNumber: 0)));

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("dict://h/d:w"), Output = output, Events = events });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(MissingCloseNotify, result.ErrorMessage);
        Assert.AreEqual("220 ok\r\n", Encoding.Latin1.GetString(output.ToArray()));
        Assert.AreEqual("* " + MissingCloseNotify, events.Transcript[^2]);
        Assert.AreEqual("* closing connection #0", events.Transcript[^1]);
    }
}
