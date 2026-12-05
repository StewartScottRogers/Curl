using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins BL-6110: a ranged TLS download closes the data connection after sending <c>ABOR</c> and
/// before reading its reply, as curl does, because vsftpd sends that reply only once the data
/// connection is closed.
/// </summary>
[TestClass]
public sealed class FtpTlsRangeAbortDataCloseTests
{
    private const string UpToTransfer =
        "220 ready\r\n331 Password required\r\n230 Logged in\r\n200 PBSZ=0\r\n200 Protection level set to P\r\n" +
        "257 \"/\" is current directory\r\n229 Entering Extended Passive Mode (|||64396|)\r\n200 Type set\r\n213 11\r\n" +
        "150 Opening BINARY mode data connection\r\n";

    [TestMethod]
    public async Task ExecuteAsync_TlsRangedDownload_ClosesTheDataConnectionBeforeReadingTheAbortReply()
    {
        var data = new TlsDataConnection();
        bool closedWhenAbortReplyRead = false;
        byte[][] replies = [.. new[] { UpToTransfer, "226 Transfer complete\r\n", "221 Bye\r\n" }.Select(Encoding.Latin1.GetBytes)];
        ScriptedConnection? control = null;
        control = new ScriptedConnection(replies)
        {
            OnRead = () =>
            {
                string sent = Encoding.Latin1.GetString(control!.Sent);
                if (sent.EndsWith("ABOR\r\n", StringComparison.Ordinal))
                {
                    closedWhenAbortReplyRead = data is { ShutDownBeforeDispose: true, IsDisposed: true };
                }
            },
        };
        var connector = new QueuedConnector(
            ConnectResult.Connected(control),
            ConnectResult.Connected(new ScriptedConnection()));
        var output = new MemoryStream();
        var context = new TransferContext { Url = CurlUrl.Parse("ftps://127.0.0.1/a.txt"), Output = output, Range = ByteRange.Bounded(0, 4) };

        TransferResult result = await new FtpProtocolHandler(connector, new QueuedListener(), new QueuedTlsProvider(ConnectResult.Connected(data))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("hello", Encoding.Latin1.GetString(output.ToArray()));
        Assert.IsTrue(closedWhenAbortReplyRead);
    }

    /// <summary>Sends "hello world", then ends; records how it was closed.</summary>
    private sealed class TlsDataConnection : IConnection
    {
        private bool sentData;

        private bool shutDown;

        public bool ShutDownBeforeDispose { get; private set; }

        public bool IsDisposed { get; private set; }

        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (sentData)
            {
                return ValueTask.FromResult(0);
            }

            sentData = true;
            int count = Math.Min(buffer.Length, "hello world".Length);
            Encoding.Latin1.GetBytes("hello world").AsSpan(0, count).CopyTo(buffer.Span);
            return ValueTask.FromResult(count);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken)
        {
            shutDown = true;
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            ShutDownBeforeDispose |= shutDown && !IsDisposed;
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
