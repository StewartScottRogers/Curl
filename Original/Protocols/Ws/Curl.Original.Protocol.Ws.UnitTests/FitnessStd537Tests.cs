using System.Net;
using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins fitness finding STD-537: <c>-I</c> on a WebSocket URL whose server sends nothing after the <c>101</c> and stays
/// open waits until the transfer is cancelled (<c>-m</c>), where it failed with 52 at once.
/// </summary>
[TestClass]
public sealed class FitnessStd537Tests
{
    private const string Head101 = "HTTP/1.1 101 Sw\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("ws://127.0.0.1:23537/")]
    [DataRow("wss://127.0.0.1:23537/")]
    public async Task ExecuteAsync_NoBodyAndAServerSilentAfterThe101_WaitsUntilCancelledAndKeepsTheReport(string url)
    {
        using CancellationTokenSource maximumTime = new();
        HeadThenSilentConnection connection = new(Encoding.Latin1.GetBytes(Head101));

        Task<TransferResult> transfer = ExecuteAsync(connection, url, maximumTime.Token);
        await connection.Waiting;
        bool endedWhileWaiting = transfer.IsCompleted;
        await maximumTime.CancelAsync();
        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(() => transfer);

        TransferReport report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        Diagnostics.Act("ended while waiting, response code", $"{endedWhileWaiting}, {report.ResponseCode}");
        Assert.IsFalse(endedWhileWaiting);
        Assert.AreEqual(101, report.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoBodyAndTheReadAfterThe101Fails_FailsWithExit56()
    {
        TransferResult result = await ExecuteAsync(
            new HeadThenSilentConnection(Encoding.Latin1.GetBytes(Head101), new IOException("broken")),
            "ws://127.0.0.1:23537/",
            CancellationToken.None);

        Diagnostics.Act("exit code, message", $"{result.ExitCode}, {result.ErrorMessage}");
        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoBodyAndAFrameSentAfterThe101_FailsWithExit52()
    {
        TransferResult result = await ExecuteAsync(
            new ScriptedConnection(Encoding.Latin1.GetBytes(Head101), [0x81, 0x01, 0x78]),
            "ws://127.0.0.1:23537/",
            CancellationToken.None);

        Diagnostics.Act("exit code, bytes written", $"{result.ExitCode}, {result.BytesTransferred}");
        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(0L, result.BytesTransferred);
    }

    private static Task<TransferResult> ExecuteAsync(IConnection connection, string url, CancellationToken cancellationToken)
    {
        WsProtocolHandler handler = new(
            new RecordingConnector(ConnectResult.Connected(connection, null, connectionNumber: 0)),
            new RecordingAuthenticator(),
            new FixedRandomSource());

        return handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            NoBody = true,
            CancellationToken = cancellationToken,
        }).AsTask();
    }

    /// <summary>Gives <paramref name="head" />, then <paramref name="failure" />, or nothing until cancelled.</summary>
    private sealed class HeadThenSilentConnection(byte[] head, IOException? failure = null) : IConnection
    {
        private readonly TaskCompletionSource waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private bool headGiven;

        public Task Waiting => waiting.Task;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!headGiven)
            {
                headGiven = true;
                head.CopyTo(buffer);
                return head.Length;
            }

            if (failure is not null)
            {
                throw failure;
            }

            waiting.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
