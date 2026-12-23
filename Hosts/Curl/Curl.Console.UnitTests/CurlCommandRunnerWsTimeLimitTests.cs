using System.Net;
using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins the <c>-v</c> lines of a <c>ws</c> transfer that <c>-m</c> ends after the <c>101</c>, end to end through the
/// production handler set, on a <see cref="SteppingTimeProvider" /> so no second is real. curl 8.24.0 (Windows) writes
/// the timeout message and then <c>closing connection #0</c> (BL-7117).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerWsTimeLimitTests
{
    private const string Head101 = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n\r\n";

    [TestMethod]
    public async Task RunAsync_VerboseMaxTimeAfterTheUpgrade_WritesTheMessageThenTheClosingLine()
    {
        SteppingTimeProvider clock = new();
        StallingAfterReplyConnector connector = new(Head101);
        MemoryStream standardOutput = new();
        MemoryStream standardError = new();
        InMemoryFileSystem files = new();
        TransferDispatch dispatch = new(
            new ProtocolDispatcher(EngineComposition.CreateProtocolHandlers(
                connector,
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"),
                new PassThroughTlsProvider(),
                new LoopbackDnsResolver())));

        Task<int> run = new CurlCommandRunner(
                _ => dispatch,
                files,
                files,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: clock)
            .RunAsync(["-sSv", "-m", "1", "ws://127.0.0.1:47933/p"]);
        await connector.Stalled;
        clock.Advance(TimeSpan.FromSeconds(1));
        int exitCode = await run.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual((int)CurlExitCode.OperationTimedOut, exitCode);
        string errorText = Encoding.ASCII.GetString(standardError.ToArray()).Replace("\r", string.Empty, StringComparison.Ordinal);
        Assert.Contains(
            "* Operation timed out after 1000 milliseconds with 0 bytes received\n"
            + "* closing connection #0\n"
            + "curl: (28) Operation timed out after 1000 milliseconds with 0 bytes received\n",
            errorText);
    }

    private sealed class StallingAfterReplyConnector(string reply) : IConnector
    {
        private readonly TaskCompletionSource stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Stalled => stalled.Task;

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            ValueTask.FromResult(ConnectResult.Connected(new Connection(Encoding.Latin1.GetBytes(reply), stalled)));

        private sealed class Connection(byte[] reply, TaskCompletionSource stalled) : IConnection
        {
            private int offset;

            public bool IsSecure => false;

            public EndPoint? RemoteEndPoint => null;

            public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
            {
                if (offset < reply.Length)
                {
                    int length = Math.Min(buffer.Length, reply.Length - offset);
                    reply.AsSpan(offset, length).CopyTo(buffer.Span);
                    offset += length;
                    return length;
                }

                stalled.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
                throw new InvalidOperationException("An infinite delay ended without being cancelled.");
            }

            public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

            public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
