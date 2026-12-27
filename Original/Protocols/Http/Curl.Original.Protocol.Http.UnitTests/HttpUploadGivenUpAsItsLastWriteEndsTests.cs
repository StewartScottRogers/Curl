using System.Net;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins <see cref="HttpUploadDuringResponse" /> for a body given up, because its response closes the connection, just as
/// its last write goes out after all: it is not reported as sent (BL-7363).
/// </summary>
[TestClass]
public sealed class HttpUploadGivenUpAsItsLastWriteEndsTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task FinishAsync_LastWriteSucceedsAlthoughTheBodyIsGivenUp_DoesNotReportTheBodySent()
    {
        HttpEarlyResponseConnection watch = new(new LastWriteEndsOnceCancelledConnection());
        HttpRequestBodyWriter writer = new(watch) { EarlyResponseRead = watch };
        int reports = 0;
        await using HttpUploadDuringResponse upload = new(watch.Turns, watch.FailWaitForResponse, writer, () => reports++);
        await upload.SendAsync(new BytesBody(new byte[100_000], "a/b"), isChunked: false, TestContext.CancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
        Assert.IsTrue(upload.IsBesideTheResponse, "The response arrived while the write was held up.");

        (bool givenUp, HttpTransferException? failure) = await upload.FinishAsync(closesConnection: true).AsTask()
            .WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);

        TestDiagnostics.For(TestContext).Assert("given up, reports of a sent body", "True, 0", $"{givenUp}, {reports}");
        Assert.IsTrue(givenUp);
        Assert.IsNull(failure);
        Assert.AreEqual(0, reports);
    }

    /// <summary>A server that takes the first of the body's two writes, answers, and holds up the second, which succeeds once it is cancelled.</summary>
    private sealed class LastWriteEndsOnceCancelledConnection : IConnection
    {
        private bool hasTakenFirstWrite;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            ReadOnlySpan<byte> head = "HTTP/1.1 200 OK\r\n"u8;
            head.CopyTo(buffer.Span);
            return ValueTask.FromResult(head.Length);
        }

        public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (hasTakenFirstWrite)
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            hasTakenFirstWrite = true;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
