using System.Net;
using System.Text;
using Curl.Http2;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// An HTTP/2 upload whose WINDOW_UPDATE another stream reads between the refused DATA write and
/// the wait for it (BL-6177).
/// </summary>
[TestClass]
public sealed class Http2SessionWindowWaitTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task WriteAsync_WhenAnotherStreamReadsTheWindowUpdateBeforeTheWait_CompletesTheUpload()
    {
        InlineAnsweredConnection connection = new();
        Http2Session session = new(connection);
        Http2StreamConnection upload = await StartAsync(session, "POST /1 HTTP/1.1\r\nHost: h\r\nContent-Length: 5\r\n\r\n", 5);
        Http2StreamConnection other = await StartAsync(session, "GET /3 HTTP/1.1\r\nHost: h\r\n\r\n", 0);
        Task settingsRead = session.ReceiveAsync(null, CancellationToken.None).AsTask();
        connection.Answer(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([new(Http2SettingIdentifier.InitialWindowSize, 0)])));
        await settingsRead;
        Task otherWait = session.ReceiveAsync(other, CancellationToken.None).AsTask();
        // The upload's next write is the receive WINDOW_UPDATE it sends after its DATA is refused and
        // before it waits, holding the frame lock: the answer given then queues the other stream for
        // the lock, ahead of the upload's wait.
        connection.OnNextWrite = () => connection.Answer(Http2FrameCodec.Serialize(Http2FrameFactory.CreateWindowUpdate(upload.StreamId, 5)));

        Diagnostics.Arrange("upload of 5 bytes with a send window of 0", "WINDOW_UPDATE 5 read by stream 3 before the upload waits, nothing after it");

        await upload.WriteAsync("hello"u8.ToArray(), CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(30));
        await otherWait;

        byte[] data = Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(upload.StreamId, "hello"u8.ToArray(), isEndStream: true));
        Diagnostics.Bytes("last DATA frame written", connection.LastDataWritten);
        Diagnostics.Act("connection reads", connection.ReadCount);
        Diagnostics.Assert("connection reads", 2, connection.ReadCount);
        CollectionAssert.AreEqual(data, connection.LastDataWritten);
        Assert.AreEqual(2, connection.ReadCount);
    }

    // A stream that saw a buffered frame may find another stream took it: waiting for the connection then would never end
    // once the server has sent everything, as with parallel uploads each answered 405 (BL-7469).
    [TestMethod]
    public async Task RouteBufferedFrameAsync_WithNoFrameBuffered_ReturnsWithoutReadingTheConnection()
    {
        InlineAnsweredConnection connection = new();
        Http2Session session = new(connection);
        Http2StreamConnection stream = await StartAsync(session, "GET /1 HTTP/1.1\r\nHost: h\r\n\r\n", 0);

        await session.RouteBufferedFrameAsync(stream, CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Diagnostics.Act("connection reads", connection.ReadCount);
        Diagnostics.Assert("connection reads", 0, connection.ReadCount);
        Assert.AreEqual(0, connection.ReadCount);
    }

    private static async Task<Http2StreamConnection> StartAsync(Http2Session session, string head, long bodyLength)
    {
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", bodyLength, ignoresBody: false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes(head), CancellationToken.None);
        return stream;
    }

    /// <summary>
    /// A connection whose read waits for <see cref="Answer" />, which runs the reader's
    /// continuation before it returns, so a test decides exactly where a frame arrives.
    /// </summary>
    private sealed class InlineAnsweredConnection : IConnection
    {
        private Memory<byte> readBuffer;

        private TaskCompletionSource<int>? read;

        public Action? OnNextWrite { get; set; }

        public int ReadCount { get; private set; }

        /// <summary>Gets the last DATA frame written.</summary>
        public byte[] LastDataWritten { get; private set; } = [];

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public void Answer(byte[] bytes)
        {
            bytes.CopyTo(readBuffer);
            read!.SetResult(bytes.Length);
        }

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            ReadCount++;
            readBuffer = buffer;
            read = new TaskCompletionSource<int>();
            return new ValueTask<int>(read.Task);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (buffer.Length > 3 && buffer.Span[3] == (byte)Http2FrameType.Data)
            {
                LastDataWritten = buffer.ToArray();
            }

            Action? action = OnNextWrite;
            OnNextWrite = null;
            action?.Invoke();
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
