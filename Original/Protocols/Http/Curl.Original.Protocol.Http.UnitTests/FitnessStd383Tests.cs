using System.Net;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-383 (BL-6570): curl 8.23.0 ignores a <c>102 Processing</c> reply
/// during the wait for <c>100 Continue</c>, so the body still goes only when the wait runs out
/// (<c>* Done waiting for 100-continue</c>), and a <c>417</c> that arrives during the wait for a
/// request with an <c>-H "Expect: 100-continue"</c> line is resent with that wait kept, so a server
/// that always answers 417 draws 51 requests and exit 47 (measured with curl 8.23.0 on loopback).
/// </summary>
[TestClass]
public sealed class FitnessStd383Tests
{
    private const string Processing = "HTTP/1.1 102 Processing\r\n\r\n";

    private const string Continue = "HTTP/1.1 100 Continue\r\n\r\n";

    private const string Final = "HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok";

    private static readonly int[] ChunkSizes = [1, 65536];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Processing, DisplayName = "102")]
    [DataRow("HTTP/1.1 102 Processing\n\n", DisplayName = "102 ended by bare line feeds")]
    [DataRow("HTTP/1.1 102 Processing\r\nX-A: b\r\nX\n\r\n", DisplayName = "102 with header lines")]
    [DataRow("HTTP/1.1 199 Odd\r\n\r\n", DisplayName = "199")]
    public async Task WaitForContinueAsync_102Arrives_KeepsWaitingAndSendsTheBodyOnlyWhenTheWaitRunsOut(string interim)
    {
        Diagnostics.Arrange("interim reply", interim);
        foreach (int chunkSize in ChunkSizes)
        {
            FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
            HttpContinueWaitConnection connection = new(new SilentAfterConnection(Encoding.Latin1.GetBytes(interim), chunkSize));

            Task<bool> wait = connection.WaitForContinueAsync(time, CancellationToken.None).AsTask();
            await time.FirstTimerCreated;
            await Task.Delay(50, TestContext.CancellationToken);
            Assert.IsFalse(wait.IsCompleted, $"The body was sent at once at chunk size {chunkSize}.");
            time.Advance(TimeSpan.FromSeconds(1));

            bool sends = await wait;
            Diagnostics.Act($"sends the body at chunk size {chunkSize}", sends);
            Assert.IsTrue(sends, $"Chunk size {chunkSize}");
            Assert.IsTrue(connection.WaitRanOut, $"Chunk size {chunkSize}");
            Assert.IsFalse(connection.AnsweredWithInformational, $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    public async Task WaitForContinueAsync_102ThenAFinalStatus_HoldsTheBodyAndReplaysBothReplies()
    {
        Diagnostics.Arrange("response", "102, then 200");
        foreach (int chunkSize in ChunkSizes)
        {
            HttpContinueWaitConnection connection = new(new ScriptedConnection(Encoding.Latin1.GetBytes(Processing + Final), chunkSize));

            bool sends = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);

            Diagnostics.Act($"sends the body at chunk size {chunkSize}", sends);
            Assert.IsFalse(sends, $"Chunk size {chunkSize}");
            Assert.IsTrue(connection.HoldsBody, $"Chunk size {chunkSize}");
            Assert.IsTrue(connection.AnsweredWithFinal2xx, $"Chunk size {chunkSize}");
            connection.Dispose();
            Assert.AreEqual(Processing + Final, await ReadAllAsync(connection), $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    public async Task WaitForContinueAsync_102ThenContinue_SendsTheBodyAtOnce()
    {
        Diagnostics.Arrange("response", "102, then 100 Continue");
        foreach (int chunkSize in ChunkSizes)
        {
            HttpContinueWaitConnection connection = new(new ScriptedConnection(Encoding.Latin1.GetBytes(Processing + Continue), chunkSize));

            bool sends = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);

            Diagnostics.Act($"sends the body at chunk size {chunkSize}", sends);
            Assert.IsTrue(sends, $"Chunk size {chunkSize}");
            Assert.IsFalse(connection.WaitRanOut, $"Chunk size {chunkSize}");
            Assert.IsTrue(connection.AnsweredWithInformational, $"Chunk size {chunkSize}");
            Assert.AreEqual(Processing + Continue, await ReadAllAsync(connection), $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    [DataRow("HTTP/1.1 102 Processing\r\n", DisplayName = "Closed inside the 102's head")]
    [DataRow("HTTP/1.1 102 Processing", DisplayName = "Closed inside the 102's line")]
    [DataRow(Processing, DisplayName = "Closed after the 102")]
    [DataRow(Processing + "HTTP/1.1 200", DisplayName = "Closed inside the next status line")]
    public async Task WaitForContinueAsync_ConnectionEndsAfter102_LeavesTheBodyUnsent(string response)
    {
        Diagnostics.Arrange("response", response);
        foreach (int chunkSize in ChunkSizes)
        {
            HttpContinueWaitConnection connection = new(new ScriptedConnection(Encoding.Latin1.GetBytes(response), chunkSize));

            bool sends = await connection.WaitForContinueAsync(new FakeTimeProvider(DateTimeOffset.UnixEpoch), CancellationToken.None);

            Diagnostics.Act($"sends the body at chunk size {chunkSize}", sends);
            Assert.IsFalse(sends, $"Chunk size {chunkSize}");
            Assert.AreEqual(response, await ReadAllAsync(connection), $"Chunk size {chunkSize}");
        }
    }

    [TestMethod]
    public async Task ExecuteAsync_102DuringTheContinueWait_SendsTheBodyOnlyAfterTheWaitAndSaysSo()
    {
        AnswersAfterTheBodyConnection connection = new(Processing, Final);
        RecordingTransferEvents events = new();
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        MemoryStream output = new();
        HttpProtocolHandler handler = new(QueueConnector.For(connection), new SilentAuthenticator());
        Diagnostics.Arrange("response", "102 at once, 200 once the body has arrived");

        Task<TransferResult> transfer = handler.ExecuteAsync(Context(events, time, output)).AsTask();
        await time.FirstTimerCreated;
        await Task.Delay(50, TestContext.CancellationToken);
        int writesBeforeTheWaitRanOut = connection.Writes;
        time.Advance(TimeSpan.FromSeconds(5));
        TransferResult result = await transfer;

        Assert.AreEqual(1, writesBeforeTheWaitRanOut, "Only the head may be written before the wait runs out.");
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("ok", Encoding.Latin1.GetString(output.ToArray()));
        CollectionAssert.IsSubsetOf(
            new[] { "Done waiting for 100-continue", "upload completely sent off: 3 bytes" }, events.Info.ToArray());
        int processing = events.Events.FindIndex(line => line.StartsWith("< HTTP/1.1 102", StringComparison.Ordinal));
        int doneWaiting = events.Events.IndexOf("* Done waiting for 100-continue");
        int ok = events.Events.FindIndex(line => line.StartsWith("< HTTP/1.1 200", StringComparison.Ordinal));
        Assert.IsTrue(processing >= 0 && processing < doneWaiting && doneWaiting < ok, string.Join("|", events.Events));
    }

    [TestMethod]
    public async Task WaitForContinueAsync_102Arrives_TellsInterimHeadArrivedBeforeTheWaitRunsOutAndServesItsBytes()
    {
        Diagnostics.Arrange("interim reply", Processing);
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        string? seen = null;
        HttpContinueWaitConnection connection = new(new SilentAfterConnection(Encoding.Latin1.GetBytes(Processing), 1));
        connection.InterimHeadArrived = async token =>
        {
            byte[] buffer = new byte[64];
            int read = await connection.ReadAsync(buffer, token);
            seen = Encoding.Latin1.GetString(buffer, 0, read);
        };

        Task<bool> wait = connection.WaitForContinueAsync(time, CancellationToken.None).AsTask();
        await time.FirstTimerCreated;
        await Task.Delay(50, TestContext.CancellationToken);
        Assert.IsFalse(wait.IsCompleted);
        Assert.AreEqual(Processing, seen);
        time.Advance(TimeSpan.FromSeconds(1));

        Assert.IsTrue(await wait);
    }

    [TestMethod]
    public async Task ExecuteAsync_417ToACustomExpectDuringTheWait_ResendsWithTheWaitKeptUntilTheRedirectLimit()
    {
        const string expectationFailed = "HTTP/1.1 417 Expectation Failed\r\nContent-Length: 0\r\n\r\n";
        const int requests = 51;
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        RepliesToEveryHeadConnection connection = new(expectationFailed);
        HttpProtocolHandler handler = new(QueueConnector.For(connection), new SilentAuthenticator());
        Diagnostics.Arrange("response", "417 to every request head, on one connection");

        Task<TransferResult> transfer = handler.ExecuteAsync(Context(new RecordingTransferEvents(), time, new MemoryStream())).AsTask();
        while (!transfer.IsCompleted)
        {
            time.Advance(TimeSpan.FromSeconds(5));
            await Task.Delay(1, TestContext.CancellationToken);
        }

        TransferResult result = await transfer;

        Diagnostics.Act("exit code, request heads", $"{result.ExitCode}, {connection.Heads}");
        Assert.AreEqual(CurlExitCode.TooManyRedirects, result.ExitCode);
        Assert.AreEqual("Maximum (50) redirects followed", result.ErrorMessage);
        Assert.AreEqual(requests, connection.Heads);
        Assert.AreEqual(417, result.Report!.ResponseCode);
    }

    private static TransferContext Context(ITransferEvents events, TimeProvider time, Stream output) =>
        new()
        {
            Url = CurlUrl.Parse("http://127.0.0.1:18260/p"),
            Output = output,
            Http = new HttpRequestOptions
            {
                Body = new BytesBody("x=1"u8.ToArray(), "application/x-www-form-urlencoded"),
                ContinueWait = TimeSpan.FromSeconds(5),
                Headers = ["Expect: 100-continue"],
            },
            Events = events,
            TimeProvider = time,
        };

    private static async Task<string> ReadAllAsync(HttpContinueWaitConnection connection)
    {
        MemoryStream all = new();
        byte[] buffer = new byte[7];
        int read;
        while ((read = await connection.ReadAsync(buffer, CancellationToken.None)) > 0)
        {
            all.Write(buffer, 0, read);
        }

        return Encoding.Latin1.GetString(all.ToArray());
    }

    /// <summary>A server that sends its bytes in reads of at most a chunk and then says nothing more, without closing.</summary>
    private sealed class SilentAfterConnection(byte[] bytes, int chunkSize) : IConnection
    {
        private int offset;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (offset == bytes.Length)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            int length = Math.Min(Math.Min(chunkSize, buffer.Length), bytes.Length - offset);
            bytes.AsMemory(offset, length).CopyTo(buffer);
            offset += length;
            return length;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A server that sends <paramref name="head" /> at once and <paramref name="body" /> once the request body arrives.</summary>
    private sealed class AnswersAfterTheBodyConnection(string head, string body) : IConnection
    {
        private readonly TaskCompletionSource bodyArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int reads;

        public int Writes { get; private set; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (reads++ == 0)
            {
                return Encoding.Latin1.GetBytes(head, buffer.Span);
            }

            await bodyArrived.Task.WaitAsync(cancellationToken);
            return reads == 2 ? Encoding.Latin1.GetBytes(body, buffer.Span) : 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (++Writes == 2)
            {
                bodyArrived.SetResult();
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    /// <summary>A server that answers every request head, as soon as its blank line arrives, with the same reply.</summary>
    private sealed class RepliesToEveryHeadConnection(string reply) : IConnection
    {
        private readonly System.Threading.Channels.Channel<byte[]> replies = System.Threading.Channels.Channel.CreateUnbounded<byte[]>();

        public int Heads { get; private set; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            byte[] next = await replies.Reader.ReadAsync(cancellationToken);
            next.CopyTo(buffer);
            return next.Length;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (Encoding.Latin1.GetString(buffer.Span).Contains("\r\n\r\n", StringComparison.Ordinal))
            {
                Heads++;
                replies.Writer.TryWrite(Encoding.Latin1.GetBytes(reply));
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
