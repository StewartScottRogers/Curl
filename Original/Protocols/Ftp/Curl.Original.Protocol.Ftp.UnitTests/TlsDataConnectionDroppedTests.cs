using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins BL-7271: a <c>PROT P</c> download whose data connection ends without the server's <c>close_notify</c> fails with
/// exit 56 and the text the connection's TLS build gives it, as the curl of each platform does; the bytes received are kept.
/// </summary>
[TestClass]
public sealed class TlsDataConnectionDroppedTests
{
    [TestMethod]
    [DataRow("schannel: server closed abruptly (missing close_notify)", DisplayName = "the Schannel build, curl 8.23.0")]
    [DataRow("Unexpected TLS EOF (missing close_notify)", DisplayName = "the OpenSSL build, curl 8.24.0")]
    public async Task ExecuteAsync_TlsDownloadDroppedWithoutCloseNotify_FailsWithTheConnectionsText(string text)
    {
        var connector = new QueuedConnector(
            ConnectResult.Connected(ScriptedConnection.FromReplies(
                "220 ready\r\n331 Password required\r\n230 Logged in\r\n200 PBSZ=0\r\n200 Protection level set to P\r\n" +
                "257 \"/\" is current directory\r\n229 Entering Extended Passive Mode (|||64396|)\r\n200 Type set\r\n" +
                "500 SIZE not understood\r\n150 Opening\r\n226 Transfer complete\r\n221 Bye\r\n")),
            ConnectResult.Connected(new ScriptedConnection()));
        var output = new MemoryStream();
        var handler = new FtpProtocolHandler(connector, new QueuedListener(), new QueuedTlsProvider(ConnectResult.Connected(new DroppedTlsConnection(text))));

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ftps://127.0.0.1/a.txt"), Output = output });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(text, result.ErrorMessage);
        Assert.AreEqual("hello", Encoding.Latin1.GetString(output.ToArray()));
    }

    /// <summary>Sends "hello", then ends without a <c>close_notify</c>.</summary>
    private sealed class DroppedTlsConnection(string text) : IConnection
    {
        private bool sentData;

        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (sentData)
            {
                throw new MissingCloseNotifyException(text);
            }

            sentData = true;
            "hello"u8.CopyTo(buffer.Span);
            return ValueTask.FromResult(5);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
