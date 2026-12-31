using System.Text;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.WebSocket;
using Curl.Protocol.Abstractions;
using Libcurl.Global;

namespace Curl.Conformance.LibTest.UnitTests;

/// <summary>
/// BL-6866: <see cref="Lib2313"/> (upstream <c>lib2313.c</c>) over a <see cref="PairScriptedWebSocket"/> that writes
/// on the pair the program's server reads what libcurl would have written, so each check of the program is reached
/// both ways without a real engine.
/// </summary>
[TestClass]
public sealed class Lib2313Tests
{
    private const int FirstLength = (2 * 65535) - 14 - 4;

    private const string More = "0123456789";

    private static readonly byte[] PingPong = Masked(0xa, "ping"u8);

    private static readonly byte[] Next = Masked(0x2, "next"u8);

    private static readonly int Failure = (int)LibTestErrorCodes.Failure;

    [TestMethod]
    public void ProgramName_IsTheUpstreamName() =>
        Assert.AreEqual("lib2313", new Lib2313(TimeProvider.System).ProgramName);

    [TestMethod]
    public void Constructor_WithoutATimeProvider_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => _ = new Lib2313(null!));

    [TestMethod]
    public async Task TestAsync_WithoutAnArgument_Throws()
    {
        var run = new PortRun(new FakeCurlEngine(), 2313);
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();
        var clock = new LibTestClock(TimeProvider.System);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib2313.TestAsync(null!, run.Steps, library, clock, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib2313.TestAsync(run.Context, null!, library, clock, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib2313.TestAsync(run.Context, run.Steps, null!, clock, CancellationToken.None).AsTask());
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Lib2313.TestAsync(run.Context, run.Steps, library, null!, CancellationToken.None).AsTask());
    }

    [TestMethod]
    public async Task TestAsync_OnACleanedUpLibrary_StopsAtTheFirstEasyInit()
    {
        var run = new PortRun(new FakeCurlEngine(), 2313);
        CurlLibrary library = await PortRun.CleanedUpLibraryAsync();

        await Lib2313.TestAsync(run.Context, run.Steps, library, new LibTestClock(TimeProvider.System), CancellationToken.None);

        Assert.AreEqual(LibTestErrorCodes.EasyInit, run.Steps.Result);
        StringAssert.EndsWith(run.Error.ToString(), $"frame of {FirstLength} bytes failed: {(int)LibTestErrorCodes.EasyInit}\n");
    }

    [TestMethod]
    public async Task RunAsync_WhenTheConnectFails_StopsAfterTheFirstFrame()
    {
        var socket = new PairScriptedWebSocket();

        (LibTestResult result, PortRun run) = await RunAsync(socket, CurlCode.CouldntConnect);

        Assert.AreEqual((int)CurlCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual($"frame of {FirstLength} bytes failed: 7\n", run.Error.ToString());
        Assert.IsEmpty(socket.Sent);
    }

    [TestMethod]
    public async Task RunAsync_WhenTheServerGetsEveryFrameAndPong_Succeeds()
    {
        var socket = new PairScriptedWebSocket();
        EnqueuePassingRuns(socket);
        EnqueuePassingOffset(socket);

        (LibTestResult result, PortRun run) = await RunAsync(socket);

        Assert.AreEqual(0, result.ExitCode);
        Assert.AreEqual(string.Empty, run.Error.ToString());
        Assert.AreEqual((11, 5L, CurlWebSocketFlags.Binary | CurlWebSocketFlags.Offset), (socket.Sent[^2].Length, socket.Sent[^2].FragmentSize, socket.Sent[^2].Flags));
    }

    [TestMethod]
    public async Task RunAsync_WhenEveryEmptyFrameGoesOut_StopsSendingThemAtTenThousand()
    {
        var socket = new PairScriptedWebSocket();
        EnqueuePassingRun(socket, FirstLength, More);
        EnqueuePassingRun(socket, 200000, null);
        EnqueuePassingRun(socket, 100000, null);
        EnqueueIdlePings(socket);
        for (int frame = 0; frame < 10000; frame++)
        {
            socket.Sends.Enqueue((CurlCode.Ok, 0, Masked(0x2, [])));
        }

        socket.Receives.Enqueue((CurlCode.Ok, []));
        socket.Sends.Enqueue((CurlCode.Ok, 0, [.. Masked(0x2, []), .. PingPong]));
        socket.Receives.Enqueue((CurlCode.SendError, []));
        EnqueuePassingOffset(socket);

        (LibTestResult result, PortRun run) = await RunAsync(socket);

        Assert.AreEqual(0, result.ExitCode, run.Error.ToString());
    }

    [TestMethod]
    [DataRow(CurlCode.RecvError, new byte[0], 56, 0)]
    [DataRow(CurlCode.Again, new byte[0], 81, 0)]
    [DataRow(CurlCode.Again, new byte[] { 0x8a, 0x80, 0, 0, 0, 0, 0 }, 81, 7)]
    public async Task RunAsync_WhenTheFirstIdlePingIsNotAnsweredAlone_FailsTheFirstFrame(CurlCode code, byte[] wire, int shownResult, int serverGot)
    {
        var socket = new PairScriptedWebSocket();
        socket.Receives.Enqueue((code, wire));

        (LibTestResult result, PortRun run) = await RunAsync(socket);

        Assert.AreEqual(Failure, result.ExitCode);
        Assert.AreEqual($"standalone PING of 0 bytes: result {shownResult}, received 0, server got {serverGot}\nframe of {FirstLength} bytes failed: {Failure}\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task RunAsync_WhenTheSecondIdlePingGetsNoPong_FailsTheFirstFrame()
    {
        var socket = new PairScriptedWebSocket();
        socket.Receives.Enqueue((CurlCode.Again, Masked(0xa, [])));

        (LibTestResult result, PortRun run) = await RunAsync(socket);

        Assert.AreEqual(Failure, result.ExitCode);
        StringAssert.StartsWith(run.Error.ToString(), "standalone PING of 125 bytes: result 81, received 0, server got 0\n");
    }

    [TestMethod]
    public async Task RunAsync_WhenTheBlockedFrameFails_StopsWithItsResult()
    {
        var socket = new PairScriptedWebSocket();
        EnqueueIdlePings(socket);
        socket.Sends.Enqueue((CurlCode.SendError, 0, []));

        (LibTestResult result, PortRun run) = await RunAsync(socket);

        Assert.AreEqual((int)CurlCode.SendError, result.ExitCode);
        Assert.AreEqual($"frame of {FirstLength} bytes failed: 55\n", run.Error.ToString());
    }

    [TestMethod]
    public async Task RunAsync_WhenTheReceiveBehindThePingFails_StopsWithItsResult()
    {
        var socket = new PairScriptedWebSocket();
        EnqueueIdlePings(socket);
        socket.Sends.Enqueue((CurlCode.Again, 0, []));
        socket.Receives.Enqueue((CurlCode.RecvError, []));

        (LibTestResult result, _) = await RunAsync(socket);

        Assert.AreEqual((int)CurlCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    public async Task RunAsync_WhenTheReceiveBehindThePingNeverEnds_GivesUpAfterAHundredTries()
    {
        var socket = new PairScriptedWebSocket();
        EnqueueIdlePings(socket);
        socket.Sends.Enqueue((CurlCode.Again, 0, []));

        (LibTestResult result, _) = await RunAsync(socket);

        Assert.AreEqual((int)CurlCode.Again, result.ExitCode);
        Assert.AreEqual(2 + 100, socket.ReceiveCount, "one receive for each idle PING, then the hundred tries behind the blocked frame's PING");
    }

    [TestMethod]
    public async Task RunAsync_WhenTheFramesRestFails_StopsWithItsResult()
    {
        var socket = new PairScriptedWebSocket();
        EnqueueUntilTheRest(socket);
        socket.Sends.Enqueue((CurlCode.SendError, 0, []));

        (LibTestResult result, _) = await RunAsync(socket);

        Assert.AreEqual((int)CurlCode.SendError, result.ExitCode);
    }

    [TestMethod]
    public async Task RunAsync_WhenTheFramesRestNeverGoesOut_TimesOutAfterTenThousandSends()
    {
        var socket = new PairScriptedWebSocket { UnscriptedSend = CurlCode.Again };
        EnqueueUntilTheRest(socket);

        (LibTestResult result, _) = await RunAsync(socket);

        Assert.AreEqual((int)CurlCode.OperationTimedOut, result.ExitCode);
        Assert.HasCount(10001, socket.Sent);
    }

    [TestMethod]
    public async Task RunAsync_WhenTheFrameAfterItFails_StopsWithItsResult()
    {
        var socket = new PairScriptedWebSocket();
        EnqueueUntilTheRest(socket);
        socket.Sends.Enqueue((CurlCode.Ok, FirstLength, [.. Masked(0x2, new byte[FirstLength]), .. PingPong]));
        socket.Sends.Enqueue((CurlCode.SendError, 0, []));

        (LibTestResult result, _) = await RunAsync(socket);

        Assert.AreEqual((int)CurlCode.SendError, result.ExitCode);
    }

    [TestMethod]
    [DataRow(false, false, false, false, 0, 0)]
    [DataRow(true, false, false, false, FirstLength + 14 + 7, FirstLength + 14)]
    [DataRow(true, true, false, false, FirstLength + 14 + 10 + 7, FirstLength + 14 + 10)]
    [DataRow(true, true, true, true, FirstLength + 14 + 10 + 16 + 1, FirstLength + 14 + 10 + 16)]
    public async Task RunAsync_WhenTheServerDidNotGetFramePongAndMoreAlone_FailsTheFirstFrame(bool frame, bool pong, bool more, bool trailing, int got, int expected)
    {
        var socket = new PairScriptedWebSocket();
        EnqueueUntilTheRest(socket);
        byte[] moreWire = more ? Masked(0x2, Encoding.ASCII.GetBytes(More)) : Masked(0x2, "x"u8);
        socket.Sends.Enqueue((CurlCode.Ok, FirstLength, [.. frame ? Masked(0x2, new byte[FirstLength]) : [], .. pong ? PingPong : []]));
        socket.Sends.Enqueue((CurlCode.Ok, More.Length, frame ? [.. moreWire, .. trailing ? new byte[] { 0 } : []] : []));

        (LibTestResult result, PortRun run) = await RunAsync(socket);

        Assert.AreEqual(Failure, result.ExitCode);
        StringAssert.StartsWith(run.Error.ToString(), $"server got {got} bytes, {expected} of them as expected\n");
    }

    [TestMethod]
    public async Task RunAsync_WhenTheFailedPongLooksRetryable_FailsTheFirstFrame()
    {
        var socket = new PairScriptedWebSocket();
        EnqueueUntilTheRest(socket);
        socket.Sends.Enqueue((CurlCode.Ok, FirstLength, [.. Masked(0x2, new byte[FirstLength]), .. PingPong]));
        socket.Sends.Enqueue((CurlCode.Ok, More.Length, Masked(0x2, Encoding.ASCII.GetBytes(More))));

        (LibTestResult result, PortRun run) = await RunAsync(socket);

        Assert.AreEqual(Failure, result.ExitCode);
        Assert.AreEqual($"frame of {FirstLength} bytes failed: {Failure}\n", run.Error.ToString());
    }

    [TestMethod]
    [DataRow(CurlCode.Ok, CurlCode.Ok, new byte[0], 44)]
    [DataRow(CurlCode.BadFunctionArgument, CurlCode.SendError, new byte[0], 55)]
    [DataRow(CurlCode.BadFunctionArgument, CurlCode.Ok, new byte[0], 44)]
    [DataRow(CurlCode.BadFunctionArgument, CurlCode.Ok, new byte[] { 0x82, 0x84, 0, 0, 0, 0, (byte)'n', (byte)'e', (byte)'x', (byte)'t', 0 }, 44)]
    public async Task RunAsync_WhenTheOversizedOffsetFrameGoesWrong_FailsIt(CurlCode refused, CurlCode next, byte[] nextWire, int expected)
    {
        var socket = new PairScriptedWebSocket();
        EnqueuePassingRuns(socket);
        socket.Sends.Enqueue((refused, 0, []));
        socket.Sends.Enqueue((next, 4, nextWire));

        (LibTestResult result, PortRun run) = await RunAsync(socket);

        Assert.AreEqual(expected == 44 ? Failure : expected, result.ExitCode);
        Assert.AreEqual($"oversized offset frame failed: {result.ExitCode}\n", run.Error.ToString());
    }

    private static async Task<(LibTestResult Result, PortRun Run)> RunAsync(PairScriptedWebSocket socket, CurlCode performResult = CurlCode.Ok)
    {
        PortRun? run = null;
        var engine = new FakeCurlEngine
        {
            WebSocket = socket,
            Performing = options => TakeThePair(options.Callbacks, run!.Context.SocketPairs, socket, performResult),
        };
        run = new PortRun(engine, 2313);
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        Task<LibTestResult> running = new Lib2313(time).RunAsync(run.Context, CancellationToken.None);
        for (int turn = 0; turn < 100000 && !running.IsCompleted; turn++)
        {
            time.Advance(TimeSpan.FromMilliseconds(10));
            await Task.Yield();
        }

        return (await running, run);
    }

    /// <summary>What the engine does with the program's socket callbacks: takes the pair end the open-socket callback names.</summary>
    private static CurlCode TakeThePair(EasyCallbackOptions callbacks, LibTestSocketPairs pairs, PairScriptedWebSocket socket, CurlCode performResult)
    {
        CurlSocket number = callbacks.OpenSocket!(CurlSocketType.IpConnection, new CurlSocketAddress(2, 1, 6, default));
        Assert.AreEqual(SocketOptionResult.AlreadyConnected, callbacks.SocketOption!(number, CurlSocketType.IpConnection));
        Assert.AreEqual(PrerequestResult.Ok, callbacks.Prerequest!("127.0.0.1", "127.0.0.1", 1, 2));
        Assert.AreEqual(0, callbacks.CloseSocket!(number));
        Assert.IsTrue(pairs.TryTakeConnection(number.Handle, out IConnection? connection));
        socket.Connection = connection;
        return performResult;
    }

    private static void EnqueuePassingRuns(PairScriptedWebSocket socket)
    {
        EnqueuePassingRun(socket, FirstLength, More);
        EnqueuePartlySentRun(socket);
        EnqueuePassingRun(socket, 100000, null);
        EnqueuePassingRun(socket, 0, null);
    }

    /// <summary>A run whose frame goes out whole once the PING arrived, then <paramref name="more"/>, and whose late PING's PONG fails.</summary>
    private static void EnqueuePassingRun(PairScriptedWebSocket socket, int length, string? more)
    {
        EnqueueIdlePings(socket);
        socket.Sends.Enqueue((CurlCode.Again, 0, []));
        socket.Receives.Enqueue((CurlCode.Ok, []));
        socket.Sends.Enqueue((CurlCode.Ok, length, [.. Masked(0x2, new byte[length]), .. PingPong]));
        if (more is not null)
        {
            socket.Sends.Enqueue((CurlCode.Ok, more.Length, Masked(0x2, Encoding.ASCII.GetBytes(more))));
        }

        socket.Receives.Enqueue((CurlCode.SendError, []));
    }

    /// <summary>The 200000-byte run, its frame sent in two parts with a blocked send between them.</summary>
    private static void EnqueuePartlySentRun(PairScriptedWebSocket socket)
    {
        EnqueueIdlePings(socket);
        socket.Sends.Enqueue((CurlCode.Ok, 1000, []));
        socket.Receives.Enqueue((CurlCode.Ok, []));
        byte[] wire = [.. Masked(0x2, new byte[200000]), .. PingPong];
        socket.Sends.Enqueue((CurlCode.Ok, 99000, wire[..50000]));
        socket.Sends.Enqueue((CurlCode.Again, 0, []));
        socket.Sends.Enqueue((CurlCode.Ok, 100000, wire[50000..]));
        socket.Receives.Enqueue((CurlCode.SendError, []));
    }

    private static void EnqueueUntilTheRest(PairScriptedWebSocket socket)
    {
        EnqueueIdlePings(socket);
        socket.Sends.Enqueue((CurlCode.Again, 0, []));
        socket.Receives.Enqueue((CurlCode.Ok, []));
    }

    private static void EnqueuePassingOffset(PairScriptedWebSocket socket)
    {
        socket.Sends.Enqueue((CurlCode.BadFunctionArgument, 0, []));
        socket.Sends.Enqueue((CurlCode.Ok, 4, Next));
    }

    private static void EnqueueIdlePings(PairScriptedWebSocket socket)
    {
        socket.Receives.Enqueue((CurlCode.Again, Masked(0xa, [])));
        socket.Receives.Enqueue((CurlCode.Again, Masked(0xa, new byte[125])));
    }

    /// <summary>A final frame of <paramref name="opcode"/> as libcurl sends it, masked with four zero bytes.</summary>
    internal static byte[] Masked(int opcode, ReadOnlySpan<byte> payload)
    {
        List<byte> frame = [(byte)(0x80 | opcode)];
        if (payload.Length < 126)
        {
            frame.Add((byte)(0x80 | payload.Length));
        }
        else if (payload.Length < 65536)
        {
            frame.AddRange([0x80 | 126, (byte)(payload.Length >> 8), (byte)payload.Length]);
        }
        else
        {
            frame.Add(0x80 | 127);
            for (int shift = 56; shift >= 0; shift -= 8)
            {
                frame.Add((byte)((long)payload.Length >> shift));
            }
        }

        frame.AddRange([0, 0, 0, 0]);
        frame.AddRange(payload.ToArray());
        return [.. frame];
    }
}
