using System.Net;
using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins BL-7253: against a server that never answers the data connection's TLS shutdown, without
/// <c>-m</c>, an upload waits curl 8.24.0's two seconds and succeeds, and a range download that sent
/// <c>ABOR</c> closes the connection without waiting for the server at all, as curl does.
/// </summary>
[TestClass]
public sealed class Bl7253TlsDataShutdownWaitTests
{
    private const string Opening =
        "220 ready\r\n331 Password required\r\n230 Logged in\r\n200 PBSZ=0\r\n200 Protection level set to P\r\n" +
        "257 \"/\" is current directory\r\n229 Entering Extended Passive Mode (|||64396|)\r\n200 Type set\r\n";

    [TestMethod]
    public async Task ExecuteAsync_TlsUploadWhoseShutdownIsNeverAnswered_EndsAfterTwoSeconds()
    {
        var data = new SilentTlsConnection();
        var time = new ImmediateTimerTimeProvider();

        TransferResult result = await RunAsync(data, Opening + "150 Ok to send data\r\n226 Transfer complete\r\n221 Bye\r\n",
            new TransferContext
            {
                Url = CurlUrl.Parse("ftps://127.0.0.1/u.txt"),
                Output = new MemoryStream(),
                Upload = new MemoryStream(Encoding.Latin1.GetBytes("up1\n")),
                TimeProvider = time,
            });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(1, data.ReadsAfterShutdown);
        CollectionAssert.Contains(time.Waits, TimeSpan.FromSeconds(2));
        Assert.IsTrue(data.Disposed);
    }

    [TestMethod]
    public async Task ExecuteAsync_TlsRangeDownloadThatSendsAbor_ClosesWithoutWaitingForTheServer()
    {
        var data = new SilentTlsConnection();
        var time = new ImmediateTimerTimeProvider();
        var output = new MemoryStream();

        TransferResult result = await RunAsync(data, Opening + "213 5\r\n150 Opening\r\n226 Transfer complete\r\n502 Not implemented\r\n221 Bye\r\n",
            new TransferContext
            {
                Url = CurlUrl.Parse("ftps://127.0.0.1/a.txt"),
                Output = output,
                Range = ByteRange.Bounded(0, 3),
                TimeProvider = time,
            });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("hell", Encoding.Latin1.GetString(output.ToArray()));
        Assert.AreEqual(0, data.ReadsAfterShutdown);
        CollectionAssert.DoesNotContain(time.Waits, TimeSpan.FromSeconds(2));
        Assert.AreEqual(1, data.ShutDowns);
        Assert.IsTrue(data.Disposed);
    }

    private static async Task<TransferResult> RunAsync(IConnection data, string replies, TransferContext context)
    {
        var connector = new QueuedConnector(
            ConnectResult.Connected(ScriptedConnection.FromReplies(replies)),
            ConnectResult.Connected(new ScriptedConnection()));

        return await new FtpProtocolHandler(connector, new QueuedListener(), new QueuedTlsProvider(ConnectResult.Connected(data))).ExecuteAsync(context);
    }

    /// <summary>Sends "hello" to a first read before the shutdown, then nothing more, not even its <c>close_notify</c>.</summary>
    private sealed class SilentTlsConnection : IConnection
    {
        private bool sentData;

        public int ShutDowns { get; private set; }

        public int ReadsAfterShutdown { get; private set; }

        public bool Disposed { get; private set; }

        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (ShutDowns > 0)
            {
                ReadsAfterShutdown++;
            }
            else if (!sentData)
            {
                sentData = true;
                int count = Math.Min(5, buffer.Length);
                "hello"u8[..count].CopyTo(buffer.Span);
                return count;
            }

            await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            throw new InvalidOperationException("The wait for the server was never cancelled.");
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken)
        {
            ShutDowns++;
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
