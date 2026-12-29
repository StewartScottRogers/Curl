using System.Collections.Generic;
using System.Net;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins the first write of an HTTP/1.1 request (BL-7602): curl 8.24.0 sends the head and the body that fits after it in one
/// write of at most 65536 bytes, even when the body's read does not finish at once, as a read of a file does not.
/// </summary>
[TestClass]
public sealed class HttpHeadAndBodyInOneWriteTests
{
    private static readonly TimeSpan NeverArrives = TimeSpan.FromSeconds(30);

    [TestMethod]
    [DataRow(100)]
    [DataRow(70000)]
    public async Task ExecuteAsync_ContentAtHandReadLate_SendsTheHeadWithWhatFitsAfterIt(int length)
    {
        WriteRecorder server = new(length);
        LateStream content = new(Encoding.ASCII.GetBytes(new string('b', length)));

        Task<TransferResult> transfer = Send(server, new StreamBody(content, length, "a/b") { IsContentAtHand = true });
        await content.Asked.WaitAsync(NeverArrives);
        Assert.IsEmpty(server.Writes);
        content.Arrive();
        await AssertSucceedsAsync(transfer);

        int head = server.Writes[0].AsSpan().IndexOf("\r\n\r\n"u8) + 4;
        Assert.AreEqual(Math.Min(65536, head + length), server.Writes[0].Length);
        Assert.AreEqual(head + length, server.Writes.Sum(write => write.Length));
    }

    [TestMethod]
    public async Task ExecuteAsync_ContentNotAtHandReadLate_SendsTheHeadFirst()
    {
        WriteRecorder server = new(3);
        LateStream content = new("abc"u8.ToArray());

        Task<TransferResult> transfer = Send(server, new StreamBody(content, 3, "a/b"));
        await content.Asked.WaitAsync(NeverArrives);
        Assert.AreEqual(1, server.Writes.Count);
        Assert.EndsWith("\r\n\r\n", Encoding.ASCII.GetString(server.Writes[0]));
        content.Arrive();
        await AssertSucceedsAsync(transfer);

        Assert.AreEqual("abc", Encoding.ASCII.GetString(server.Writes[1]));
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadSayingItIsAtHandReadLate_SendsTheHeadWithIt()
    {
        WriteRecorder server = new(3);
        LateStream content = new SayingLateStream("abc"u8.ToArray(), atHand: true);

        Task<TransferResult> transfer = Execute(server, Context(new HttpRequestOptions(), content));
        await content.Asked.WaitAsync(NeverArrives);
        Assert.IsEmpty(server.Writes);
        content.Arrive();
        await AssertSucceedsAsync(transfer);

        Assert.AreEqual(1, server.Writes.Count);
        Assert.EndsWith("\r\n\r\nabc", Encoding.ASCII.GetString(server.Writes[0]));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "a stream that is no file")]
    [DataRow(true, DisplayName = "a wrapper that says it is not at hand")]
    public async Task ExecuteAsync_SeekableUploadNotAtHandReadLate_SendsTheHeadFirst(bool wrapper)
    {
        WriteRecorder server = new(3);
        LateStream content = wrapper ? new SayingLateStream("abc"u8.ToArray(), atHand: false) : new LateStream("abc"u8.ToArray());

        Task<TransferResult> transfer = Execute(server, Context(new HttpRequestOptions(), content));
        await content.Asked.WaitAsync(NeverArrives);
        Assert.AreEqual(1, server.Writes.Count);
        Assert.EndsWith("\r\n\r\n", Encoding.ASCII.GetString(server.Writes[0]));
        content.Arrive();
        await AssertSucceedsAsync(transfer);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadedFileOnDisk_SendsTheHeadWithIt()
    {
        string path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, "abc");
            WriteRecorder server = new(3);
            await using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1, useAsync: true);

            await AssertSucceedsAsync(Execute(server, Context(new HttpRequestOptions(), file)));

            Assert.AreEqual(1, server.Writes.Count);
            Assert.EndsWith("\r\n\r\nabc", Encoding.ASCII.GetString(server.Writes[0]));
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static TransferContext Context(HttpRequestOptions http, Stream? upload) => new()
    {
        Url = CurlUrl.Parse("http://example.com/a"),
        Output = new MemoryStream(),
        Http = http,
        Upload = upload,
    };

    private static Task<TransferResult> Send(WriteRecorder server, StreamBody body) =>
        Execute(server, Context(new HttpRequestOptions { Body = body }, upload: null));

    private static Task<TransferResult> Execute(WriteRecorder server, TransferContext context) =>
        new HttpProtocolHandler(new QueueConnector(ConnectResult.Connected(server)), new SilentAuthenticator()).ExecuteAsync(context).AsTask();

    private static async Task AssertSucceedsAsync(Task<TransferResult> transfer)
    {
        TransferResult result = await transfer.WaitAsync(NeverArrives);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
    }

    /// <summary>A seekable stream whose reads finish only once the test lets the content arrive.</summary>
    private class LateStream(byte[] content) : MemoryStream(content, writable: false)
    {
        private readonly TaskCompletionSource asked = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Asked => asked.Task;

        public void Arrive() => arrived.SetResult();

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            asked.TrySetResult();
            await arrived.Task.WaitAsync(cancellationToken);
            return Read(buffer.Span);
        }
    }

    private sealed class SayingLateStream(byte[] content, bool atHand) : LateStream(content), IContentAtHandSource
    {
        public bool IsContentAtHand => atHand;
    }

    /// <summary>Records each write on its own and answers 200 once the whole body has been written.</summary>
    private sealed class WriteRecorder(int bodyLength) : IConnection
    {
        private readonly TaskCompletionSource whole = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private byte[] answer = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray();

        public List<byte[]> Writes { get; } = [];

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            await whole.Task.WaitAsync(cancellationToken);
            int count = Math.Min(answer.Length, buffer.Length);
            answer.AsSpan(0, count).CopyTo(buffer.Span);
            answer = answer[count..];
            return count;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            Writes.Add(buffer.ToArray());
            byte[] sent = [.. Writes.SelectMany(write => write)];
            int end = sent.AsSpan().IndexOf("\r\n\r\n"u8);
            if (end >= 0 && sent.Length - end - 4 >= bodyLength)
            {
                whole.TrySetResult();
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
