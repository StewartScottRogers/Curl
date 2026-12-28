using System.Net;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7426: a final 2xx an HTTP/2 stream has received counts as the answer to the wait for <c>100 Continue</c>
/// before the wait's own read of the status line has run, so a send that fails in between still delivers it.
/// </summary>
[TestClass]
public sealed class HttpContinueWaitFinal2xxTests
{
    [TestMethod]
    [DataRow("200", true)]
    [DataRow("500", false)]
    [DataRow("103", false)]
    public async Task AnsweredWithFinal2xx_TheStreamHasTakenTheHeadAndNoStatusLineIsReadYet_FollowsTheStatus(string status, bool expected)
    {
        // The head, then window for the stream only; the connection fails the body's next DATA write.
        byte[] answer =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. ResponseHead(status),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateWindowUpdate(0, 65535)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateWindowUpdate(1, 65535)),
        ];
        FailsPastTheFirstWindowConnection connection = new(answer);
        Http2StreamConnection stream = new(new Http2Session(connection), "http", 200000);
        using HttpContinueWaitConnection waiting = new(stream) { ContinueWait = TimeSpan.FromSeconds(1), IsMultiplexedStream = true, Http2Stream = stream };
        await waiting.WriteAsync("POST /x HTTP/1.1\r\nHost: h\r\nContent-Length: 200000\r\n\r\n"u8.ToArray(), CancellationToken.None);

        try
        {
            await waiting.WriteAsync(new byte[200000], CancellationToken.None);
        }
        catch (Exception exception) when (exception is IOException or HttpTransferException)
        {
            // The send failed, or the error status stopped it: the question is what was answered by then.
        }

        Assert.AreEqual(expected, waiting.AnsweredWithFinal2xx);
    }

    private static byte[] ResponseHead(string status) =>
        Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([new HeaderField(":status", status)]), isEndStream: false, isEndHeaders: true));

    /// <summary>Gives its bytes once the first window's 65535 body bytes were written, and fails every DATA write after them.</summary>
    private sealed class FailsPastTheFirstWindowConnection(byte[] answer) : IConnection
    {
        private readonly TaskCompletionSource windowUsed = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly MemoryStream toRead = new(answer);

        private long written;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            await windowUsed.Task.WaitAsync(cancellationToken);
            return toRead.Read(buffer.Span);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            // Only a DATA frame: the stream's read of the server's SETTINGS writes its acknowledgement meanwhile.
            if (written > 65535 && buffer.Span[3] == (byte)Http2FrameType.Data)
            {
                throw new IOException("The connection is gone.");
            }

            written += buffer.Length;
            if (written > 65535)
            {
                windowUsed.TrySetResult();
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
