using System.Net;
using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7418: a 1xx head that arrives while an HTTP/1.1 upload is held up goes to the header output at once, and once
/// only, as curl 8.24.0 writes it. In every test the server sends its next bytes only after the header output holds the
/// 1xx head, so a transfer that keeps it until the body is sent does not end.
/// </summary>
[TestClass]
public sealed class HttpInterimHeadDuringHttp1UploadTests
{
    private const string Continue = "HTTP/1.1 100 Continue\r\n\r\n";

    private const string EarlyHints = "HTTP/1.1 103 Early Hints\r\nLink: </a>\r\n\r\n";

    private const string Refusal = "HTTP/1.1 413 Too Large\r\nContent-Length: 0\r\n\r\n";

    private const string Success = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n";

    private static readonly TimeSpan NeverArrives = TimeSpan.FromSeconds(30);

    private static readonly byte[] Content = new byte[200_000];

    private readonly PushedBytesConnection peer = new();

    private readonly RecordingTransferEvents events = new();

    private readonly FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);

    [TestMethod]
    [DataRow(false, DisplayName = "without Expect")]
    [DataRow(true, DisplayName = "after the wait for 100 Continue ran out")]
    public async Task ExecuteAsync_1xxHeadsArriveWhileAWriteIsHeldUp_WritesEachAtOnce(bool expects)
    {
        HeldAfterFirstWriteConnection held = new(peer);
        ExpectedTextStream headers = new();

        Task<TransferResult> transfer = StartAsync(held, headers, Body(new MemoryStream(Content)), expects);
        if (expects)
        {
            time.Advance(HttpRequestOptions.DefaultContinueWait);
        }

        await held.WriteHeld.WaitAsync(NeverArrives);
        Push(Continue[..^2]);
        await peer.DrainedAsync().WaitAsync(NeverArrives);
        Push(Continue[^2..]);
        await headers.HoldsAsync(Continue).WaitAsync(NeverArrives);
        Push(EarlyHints);
        await headers.HoldsAsync(Continue + EarlyHints).WaitAsync(NeverArrives);
        Push(Refusal);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(Continue + EarlyHints + Refusal, headers.Text);
        Assert.AreEqual(1, events.Events.Count(line => line == "< HTTP/1.1 100 Continue\r\n"));
    }

    [TestMethod]
    public async Task ExecuteAsync_A413InTheSameReadAsThe100_StopsTheUploadHeldUpAndIsDelivered()
    {
        ExpectedTextStream headers = new();

        Task<TransferResult> transfer = StartAsync(new HeldAfterFirstWriteConnection(peer), headers, Body(new MemoryStream(Content)), expects: true);
        Push(Continue + Refusal);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(Continue + Refusal, headers.Text);
    }

    [TestMethod]
    public async Task ExecuteAsync_A103ArrivesWhileTheBodysSourceWaits_WritesItAtOnce()
    {
        ExpectedTextStream headers = new();
        PausedReadStream source = new(Content[..100]);

        Task<TransferResult> transfer = StartAsync(peer, headers, Body(source));
        Push(EarlyHints);
        await headers.HoldsAsync(EarlyHints).WaitAsync(NeverArrives);
        source.Unpause();
        Push(Success);
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(EarlyHints + Success, headers.Text);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheHeaderOutputFailsOnA103WhileAWriteIsHeldUp_FailsWith23AndCancelsTheWrite()
    {
        HeldAfterFirstWriteConnection held = new(peer);
        using FailingWriteStream headers = new(failingWrite: 1, new IOException("full"));

        Task<TransferResult> transfer = StartAsync(held, headers, Body(new MemoryStream(Content)));
        await held.WriteHeld.WaitAsync(NeverArrives);
        Push(EarlyHints);
        TransferResult result = await transfer.WaitAsync(NeverArrives);
        await held.WriteCancelled.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(103, result.Report!.ResponseCode);
    }

    private static StreamBody Body(Stream source) => new(source, null, "a/b");

    private void Push(string text) => peer.Push(Encoding.Latin1.GetBytes(text));

    private Task<TransferResult> StartAsync(IConnection connection, Stream headers, HttpRequestBody body, bool expects = false)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://h/x"),
            Output = new MemoryStream(),
            HeaderOutput = headers,
            Events = events,
            TimeProvider = time,
            Http = new HttpRequestOptions
            {
                Version = HttpVersionPreference.Http11,
                Headers = [expects ? "Expect: 100-continue" : "Expect:"],
                Body = body,
            },
        };

        return new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator()).ExecuteAsync(context).AsTask();
    }

    /// <summary>A connection to a server that stops reading after the first write: every later one waits until it is cancelled.</summary>
    private sealed class HeldAfterFirstWriteConnection(PushedBytesConnection peer) : IConnection
    {
        private readonly TaskCompletionSource writeHeld = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource writeCancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private bool hasWritten;

        public Task WriteHeld => writeHeld.Task;

        public Task WriteCancelled => writeCancelled.Task;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => peer.ReadAsync(buffer, cancellationToken);

        public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!hasWritten)
            {
                hasWritten = true;
                return;
            }

            writeHeld.TrySetResult();
            using CancellationTokenRegistration cancelled = cancellationToken.Register(() => writeCancelled.TrySetResult());
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
