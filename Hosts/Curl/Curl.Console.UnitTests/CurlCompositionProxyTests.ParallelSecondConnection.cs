using System.Net;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins how many connections a <c>-Z</c> run opens when a transfer sends a second request, answering a challenge or following a
/// redirect: curl 8.24.0 then stops holding the next transfer for the connection, which is busy, so that one opens its own
/// (measured on Windows against <c>Record-CurlExchange.ps1 -ServeConcurrently</c> with the second answers delayed, BL-7642).
/// </summary>
public sealed partial class CurlCompositionProxyTests
{
    private const string FoundNext = "HTTP/1.1 302 Found\r\nLocation: /next\r\nContent-Length: 0\r\n\r\n";

    [TestMethod]
    public async Task RunAsync_TwoParallelTransfersThroughADigestProxyWithASlowAnswer_OpensASecondConnection()
    {
        SlowSecondAnswerDialer server = new(Latin1(DigestProxyChallenge), Latin1(Hello));

        Run run = await RunThroughPoolAsync(
            server, "-sS", "-Z", "--proxy-digest", "-U", "u:p", "-x", "127.0.0.1:18238", "http://example.com/a", "http://example.com/b");

        Assert.AreEqual(0, run.ExitCode, run.StandardError);
        Assert.AreEqual(2, server.Dials);
    }

    [TestMethod]
    public async Task RunAsync_TwoParallelTransfersOfWhichOneFollowsARedirectToASlowAnswer_OpensASecondConnection()
    {
        SlowSecondAnswerDialer server = new(Latin1(FoundNext), Latin1(Hello));

        Run run = await RunThroughPoolAsync(server, "-sS", "-Z", "-L", "http://example.com/a", "http://example.com/b");

        Assert.AreEqual(0, run.ExitCode, run.StandardError);
        Assert.AreEqual(2, server.Dials);
    }

    [TestMethod]
    public async Task RunAsync_TwoParallelTransfersWithNoSecondRequest_ReuseTheFirstConnection()
    {
        ScriptedConnector server = new([Latin1(Hello), Latin1(Hello)]);

        Run run = await RunThroughPoolAsync(
            new ScriptedTcpDialer(server), "-sS", "-Z", "-x", "127.0.0.1:18238", "http://example.com/a", "http://example.com/b");

        Assert.AreEqual(0, run.ExitCode, run.StandardError);
        Assert.HasCount(1, server.Targets);
    }

    /// <summary>Runs through the production composition over <paramref name="dialer" />'s connections, pooled.</summary>
    private async Task<Run> RunThroughPoolAsync(ITcpDialer dialer, params string[] arguments)
    {
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();

        Diagnostics.ArrangeCommandLine(arguments);
        int exitCode = await CurlComposition
            .CreateRunner(
                standardOutput,
                standardError,
                standardInput,
                dialer,
                new LoopbackDnsResolver(),
                new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"))
            .RunAsync(arguments);

        Run run = new(exitCode, Latin1(standardOutput.ToArray()), Latin1(standardError.ToArray()));
        Diagnostics.ActRun(run.ExitCode, run.StandardOutput, run.StandardError);
        return run;
    }

    /// <summary>
    /// A dialer whose first connection reads <paramref name="first" /> and then <paramref name="answer" />, the latter only once a
    /// second connection has been dialled or five seconds have passed; every later connection reads <paramref name="answer" />.
    /// </summary>
    private sealed class SlowSecondAnswerDialer(byte[] first, byte[] answer) : ITcpDialer
    {
        private readonly TaskCompletionSource secondDial = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Gets how many connections were dialled.</summary>
        public int Dials { get; private set; }

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            Dials++;
            if (Dials > 1)
            {
                secondDial.TrySetResult();
            }

            IConnection connection = Dials == 1
                ? new HeldReadConnection([first, answer], secondDial.Task)
                : new HeldReadConnection([answer], Task.CompletedTask);
            return ValueTask.FromResult(new DialedTcpConnection(connection, new IPEndPoint(IPAddress.Loopback, 50000)));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    /// <summary>A connection that gives one of <paramref name="reads" /> per read, each after the first once <paramref name="release" /> ends.</summary>
    private sealed class HeldReadConnection(byte[][] reads, Task release) : IConnection
    {
        private int next;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (next == reads.Length)
            {
                return 0;
            }

            if (next > 0)
            {
                await Task.WhenAny(release, Task.Delay(TimeSpan.FromSeconds(5), cancellationToken));
            }

            byte[] read = reads[next++];
            read.CopyTo(buffer);
            return read.Length;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
