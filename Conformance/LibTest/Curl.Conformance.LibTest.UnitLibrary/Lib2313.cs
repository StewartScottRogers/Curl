using System.Globalization;
using System.Text;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.WebSocket;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;
using Libcurl.WebSocket;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib2313.c</c>: connect-only WebSocket transfers (<c>CURLOPT_CONNECT_ONLY</c> 2) over a socket pair the
/// open-socket callback hands libcurl already connected (<see cref="LibTestContext.SocketPairs"/>), the program playing
/// the server on the other end, with the send buffer held to 4096 bytes. In each run a standalone PING of 0 and of 125
/// bytes must get its PONG before <c>curl_ws_recv</c> answers <c>CURLE_AGAIN</c>; then a binary frame that does not fit
/// is sent, a PING and a one-byte frame arrive, and the server must get the frame, the PONG after its last byte and then
/// the next frame; then, with the server's reading shut down, a PING's PONG must fail the receive with
/// <c>CURLE_SEND_ERROR</c>. Last, a new <c>CURLWS_OFFSET</c> frame given more than its size is refused with
/// <c>CURLE_BAD_FUNCTION_ARGUMENT</c> before anything is sent. The pairs are in memory, so every platform runs all of it:
/// upstream compiles the body out where it has no <c>socketpair</c> (Windows) and runs the shut-down step on Linux
/// only, and the debug build's <c>CURL_WS_CHUNK_EAGAIN</c> run is left out as the release build leaves it (BL-6866).
/// </summary>
/// <param name="timeProvider">The time the program's 10-millisecond waits are measured on.</param>
public sealed class Lib2313(TimeProvider timeProvider) : ILibTest
{
    /// <summary>How many bytes the send buffer holds while frames are blocked, <c>t2313_bufsize(ctx, 4096)</c>.</summary>
    public const int SmallBufferSize = 4096;

    /// <summary>How many bytes the send buffer holds when it is grown.</summary>
    public const int LargeBufferSize = 1024 * 1024;

    private static readonly byte[] Upgrade = Encoding.ASCII.GetBytes(
        "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: s3pPLMBiTxaQ9kYGzzhZRbK+xOo=\r\n\r\n");

    private static readonly byte[] PingAndFrame = [0x89, 0x04, (byte)'p', (byte)'i', (byte)'n', (byte)'g', 0x82, 0x01, (byte)'x'];

    private static readonly byte[] Payload = new byte[200000];

    private readonly TimeProvider timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    /// <summary>When a run grows the send buffer: <c>T2313_GROW_NEVER</c>, <c>_BEFORE_RECV</c> or <c>_AFTER_RECV</c>.</summary>
    public enum Growth
    {
        /// <summary>Never.</summary>
        Never,

        /// <summary>Before the receive, which then sends the frame's rest.</summary>
        BeforeReceive,

        /// <summary>After the receive, so one more send sends all of it.</summary>
        AfterReceive,
    }

    /// <inheritdoc/>
    public string ProgramName => "lib2313";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        var clock = new LibTestClock(timeProvider);
        return LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, clock, cancellationToken));
    }

    /// <summary>The program's body after <c>global_init</c>: the four runs, then the oversized offset frame.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="clock">The program's clock, for the waits.</param>
    /// <param name="cancellationToken">Stops the transfers.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, LibTestClock clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(clock);
        Lib2313Run run = new(context, steps, library, clock, cancellationToken);

        // the send buffer is two chunks of 65535 bytes: the PONG's head fills what this frame leaves and its payload goes beyond the soft limit
        CurlCode result = await run.FrameAsync((2 * 65535) - 14 - 4, Growth.Never, "0123456789").ConfigureAwait(false);
        if (result == CurlCode.Ok)
        {
            // the PONG waits for the frame and goes out with its last bytes
            result = await run.FrameAsync(Payload.Length, Growth.AfterReceive, null).ConfigureAwait(false);
        }

        if (result == CurlCode.Ok)
        {
            // receiving sends the rest of the frame, the retry has to notice
            result = await run.FrameAsync(100000, Growth.BeforeReceive, null).ConfigureAwait(false);
        }

        if (result == CurlCode.Ok)
        {
            // the same for an empty frame
            result = await run.FrameAsync(0, Growth.BeforeReceive, null).ConfigureAwait(false);
        }

        steps.Result = result == CurlCode.Ok ? await run.OversizedOffsetFrameAsync().ConfigureAwait(false) : result;
    }

    /// <summary>One <c>test_lib2313</c>'s transfers, sharing its context, steps, library, clock and cancellation.</summary>
    private sealed class Lib2313Run(LibTestContext context, LibTestSteps steps, CurlLibrary library, LibTestClock clock, CancellationToken cancellationToken)
    {
        private TextWriter Error => context.StandardError;

        /// <summary><c>t2313_run</c>: one frame of <paramref name="length"/> bytes that does not fit while a PING arrives.</summary>
        public async ValueTask<CurlCode> FrameAsync(int length, Growth growth, string? more)
        {
            Lib2313Server server = new(context.SocketPairs.Create());
            (CurlCode result, CurlEasy? easy) = await OpenAsync(server).ConfigureAwait(false);
            if (result == CurlCode.Ok)
            {
                result = await ExchangeAsync(easy!, server, length, growth, more).ConfigureAwait(false);
            }

            if (result != CurlCode.Ok)
            {
                Error.Write(string.Create(CultureInfo.InvariantCulture, $"frame of {length} bytes failed: {(int)result}\n"));
            }

            await DisposeAsync(easy).ConfigureAwait(false);
            return result;
        }

        /// <summary><c>t2313_offset</c>: a new <c>CURLWS_OFFSET</c> frame given more than its size is refused and the next frame still goes out.</summary>
        public async ValueTask<CurlCode> OversizedOffsetFrameAsync()
        {
            Lib2313Server server = new(context.SocketPairs.Create());
            (CurlCode result, CurlEasy? easy) = await OpenAsync(server).ConfigureAwait(false);
            if (result == CurlCode.Ok)
            {
                result = await RefuseOversizedThenSendNextAsync(easy!, server).ConfigureAwait(false);
            }

            if (result != CurlCode.Ok)
            {
                Error.Write(string.Create(CultureInfo.InvariantCulture, $"oversized offset frame failed: {(int)result}\n"));
            }

            await DisposeAsync(easy).ConfigureAwait(false);
            return result;
        }

        /// <summary>The body of <c>t2313_offset</c> once connected.</summary>
        private async ValueTask<CurlCode> RefuseOversizedThenSendNextAsync(CurlEasy easy, Lib2313Server server)
        {
            CurlWebSocketSendResult refused = await easy.WebSocketSendAsync(Encoding.ASCII.GetBytes("hello world"), 5, CurlWebSocketFlags.Binary | CurlWebSocketFlags.Offset, cancellationToken).ConfigureAwait(false);
            if (refused != new CurlWebSocketSendResult(CurlCode.BadFunctionArgument, 0))
            {
                return LibTestErrorCodes.Failure;
            }

            CurlCode result = await SendAllAsync(easy, server, Encoding.ASCII.GetBytes("next")).ConfigureAwait(false);
            if (result != CurlCode.Ok)
            {
                return result;
            }

            await WaitForAsync(server, 10).ConfigureAwait(false);
            return IsTheOnlyFrame(server, 0x2, "next"u8) ? CurlCode.Ok : LibTestErrorCodes.Failure;
        }

        /// <summary>Whether everything the server read is one frame of <paramref name="opcode"/> carrying <paramref name="data"/>.</summary>
        private static bool IsTheOnlyFrame(Lib2313Server server, int opcode, ReadOnlySpan<byte> data)
        {
            int offset = 0;
            return server.TryTakeFrame(ref offset, opcode, data) && offset == server.ReceivedLength;
        }

        private static async ValueTask DisposeAsync(CurlEasy? easy)
        {
            if (easy is not null)
            {
                await easy.DisposeAsync().ConfigureAwait(false);
            }
        }

        /// <summary><c>t2313_open</c>: connects through the pair and reads the upgrade request.</summary>
        private async ValueTask<(CurlCode Result, CurlEasy? Easy)> OpenAsync(Lib2313Server server)
        {
            server.ForgetReceived();
            server.Pair.BufferSize = SmallBufferSize;
            if (!steps.EasyInit(library, out CurlEasy? easy))
            {
                return (steps.Result, null);
            }

            // every option here is valid, so upstream's easy_setopt checks never stop the program
            LibTestSocketPair pair = server.Pair;
            LibTestRun.SetOptionsUnchecked(easy,
            [
                (CurlOption.Url, "ws://127.0.0.1:1/"),
                (CurlOption.ConnectOnly, 2L),
                (CurlOption.Opensocketfunction, (OpenSocketCallback)((_, _) => new CurlSocket(pair.LibcurlSocket))),
                (CurlOption.Sockoptfunction, (SocketOptionCallback)((_, _) => SocketOptionResult.AlreadyConnected)),
                (CurlOption.Closesocketfunction, (CloseSocketCallback)(_ => 0)),
                (CurlOption.Prereqfunction, (PrerequestCallback)((_, _, _, _) => QueueUpgrade(pair))),
            ]);
            CurlCode result = await easy.PerformAsync(cancellationToken).ConfigureAwait(false);
            if (result == CurlCode.Ok)
            {
                server.Drain();
                server.ForgetReceived();
            }

            return (result, easy);
        }

        /// <summary><c>t2313_prereq</c>: queues the upgrade response before the request goes out.</summary>
        private static PrerequestResult QueueUpgrade(LibTestSocketPair pair)
        {
            pair.ServerWrite(Upgrade);
            return PrerequestResult.Ok;
        }

        /// <summary>The body of <c>t2313_run</c> once connected.</summary>
        private async ValueTask<CurlCode> ExchangeAsync(CurlEasy easy, Lib2313Server server, int length, Growth growth, string? more)
        {
            CurlCode result = await IdlePingsAsync(easy, server).ConfigureAwait(false);
            return result == CurlCode.Ok ? await BlockedFrameAsync(easy, server, length, growth, more).ConfigureAwait(false) : result;
        }

        /// <summary>The standalone PINGs of 0 and 125 bytes, with room for the PONGs (kernels charging per write).</summary>
        private async ValueTask<CurlCode> IdlePingsAsync(CurlEasy easy, Lib2313Server server)
        {
            server.Pair.BufferSize = LargeBufferSize;
            CurlCode result = await IdlePingAsync(easy, server, 0).ConfigureAwait(false);
            return result == CurlCode.Ok ? await IdlePingAsync(easy, server, 125).ConfigureAwait(false) : result;
        }

        /// <summary>A frame that does not fit while a PING arrives: its rest, the PONG and <paramref name="more"/> must follow in order.</summary>
        private async ValueTask<CurlCode> BlockedFrameAsync(CurlEasy easy, Lib2313Server server, int length, Growth growth, string? more)
        {
            server.Pair.BufferSize = SmallBufferSize;
            (CurlWebSocketSendResult blocked, int empty) = await SendBlockedFrameAsync(easy, length).ConfigureAwait(false);
            if (blocked.Result is not (CurlCode.Ok or CurlCode.Again))
            {
                return blocked.Result;
            }

            server.Pair.ServerWrite(PingAndFrame);
            CurlCode result = await ReceiveBehindThePingAsync(easy, server, growth).ConfigureAwait(false);
            if (result != CurlCode.Ok)
            {
                return result;
            }

            result = await SendTheRestAsync(easy, server, Payload.AsMemory(blocked.BytesSent, length - blocked.BytesSent), more).ConfigureAwait(false);
            return result == CurlCode.Ok ? await CheckReceivedAsync(easy, server, length, empty, more).ConfigureAwait(false) : result;
        }

        /// <summary>
        /// Sends the frame, most of which stays in the send buffer; with <paramref name="length"/> 0, empty frames until
        /// one is blocked.
        /// </summary>
        /// <returns>The last send's result and how many empty frames were sent whole first.</returns>
        private async ValueTask<(CurlWebSocketSendResult Sent, int Empty)> SendBlockedFrameAsync(CurlEasy easy, int length)
        {
            int empty = 0;
            CurlWebSocketSendResult sent;
            do
            {
                sent = await easy.WebSocketSendAsync(Payload.AsMemory(0, length), 0, CurlWebSocketFlags.Binary, cancellationToken).ConfigureAwait(false);
            }
            while (length == 0 && sent.Result == CurlCode.Ok && ++empty < 10000);
            return (sent, empty);
        }

        /// <summary>Receiving the frame behind the PING makes libcurl queue the PONG.</summary>
        private async ValueTask<CurlCode> ReceiveBehindThePingAsync(CurlEasy easy, Lib2313Server server, Growth growth)
        {
            if (growth == Growth.BeforeReceive)
            {
                server.Pair.BufferSize = LargeBufferSize;
                server.Drain();
            }

            CurlCode result = CurlCode.Again;
            for (int round = 0; result == CurlCode.Again && round < 100; round++)
            {
                result = (await easy.WebSocketRecvAsync(new byte[16], cancellationToken).ConfigureAwait(false)).Result;
                if (result == CurlCode.Again)
                {
                    await clock.WaitAsync(10, cancellationToken).ConfigureAwait(false);
                }
            }

            if (growth == Growth.AfterReceive)
            {
                server.Pair.BufferSize = LargeBufferSize;
            }

            return result;
        }

        /// <summary>Sends the frame's rest and then <paramref name="more"/>, if given, while the server reads.</summary>
        private async ValueTask<CurlCode> SendTheRestAsync(CurlEasy easy, Lib2313Server server, ReadOnlyMemory<byte> rest, string? more)
        {
            server.Drain();
            CurlCode result = await SendAllAsync(easy, server, rest).ConfigureAwait(false);
            return result == CurlCode.Ok && more is not null ? await SendAllAsync(easy, server, Encoding.ASCII.GetBytes(more)).ConfigureAwait(false) : result;
        }

        /// <summary><c>t2313_send</c>: sends the rest of a frame while the server reads.</summary>
        private async ValueTask<CurlCode> SendAllAsync(CurlEasy easy, Lib2313Server server, ReadOnlyMemory<byte> bytes)
        {
            int offset = 0;
            CurlCode? ended = null;
            for (int round = 0; ended is null && round < 10000; round++)
            {
                CurlWebSocketSendResult sent = await easy.WebSocketSendAsync(bytes[offset..], 0, CurlWebSocketFlags.Binary, cancellationToken).ConfigureAwait(false);
                offset += sent.BytesSent;
                server.Drain();
                ended = EndOfSending(sent.Result, offset == bytes.Length);
            }

            return ended ?? CurlCode.OperationTimedOut;
        }

        /// <summary>What ends <c>t2313_send</c> after one send: a failure, or <see cref="CurlCode.Ok"/> once all is sent; <see langword="null"/> to send again.</summary>
        private static CurlCode? EndOfSending(CurlCode result, bool isAllSent) => result switch
        {
            CurlCode.Ok when isAllSent => CurlCode.Ok,
            CurlCode.Ok or CurlCode.Again => null,
            _ => result,
        };

        /// <summary>
        /// With no further call, the server must have got the frame (or the empty frames), the PONG and then
        /// <paramref name="more"/>; then the shut-down step.
        /// </summary>
        private async ValueTask<CurlCode> CheckReceivedAsync(CurlEasy easy, Lib2313Server server, int length, int empty, string? more)
        {
            int wanted = (length > 0 ? 14 + length : (empty + 1) * 6) + 6 + 4 + (more is null ? 0 : 6 + more.Length);
            await WaitForAsync(server, wanted).ConfigureAwait(false);
            int offset = 0;
            if (!IsFramesPongAndMore(server, ref offset, length, empty, more))
            {
                Error.Write(string.Create(CultureInfo.InvariantCulture, $"server got {server.ReceivedLength} bytes, {offset} of them as expected\n"));
                return LibTestErrorCodes.Failure;
            }

            return await FailedPongAsync(easy, server).ConfigureAwait(false);
        }

        /// <summary>Whether the server read the frame (or the empty frames), the PONG, <paramref name="more"/> and nothing else.</summary>
        private static bool IsFramesPongAndMore(Lib2313Server server, ref int offset, int length, int empty, string? more)
        {
            int frames = 0;
            while (frames <= empty && server.TryTakeFrame(ref offset, 0x2, Payload.AsSpan(0, length)))
            {
                frames++;
            }

            return frames > empty && server.TryTakeFrame(ref offset, 0xa, "ping"u8) && IsMoreNext(server, ref offset, more) && offset == server.ReceivedLength;
        }

        private static bool IsMoreNext(Lib2313Server server, ref int offset, string? more) =>
            more is null || server.TryTakeFrame(ref offset, 0x2, Encoding.ASCII.GetBytes(more));

        /// <summary>A failed automatic reply must not look like a retryable receive.</summary>
        private async ValueTask<CurlCode> FailedPongAsync(CurlEasy easy, Lib2313Server server)
        {
            server.Pair.ShutDownServerReading();
            server.Pair.ServerWrite([0x89, 0x00]);
            CurlWebSocketReceiveResult received = await easy.WebSocketRecvAsync(new byte[16], cancellationToken).ConfigureAwait(false);
            return received == new CurlWebSocketReceiveResult(CurlCode.SendError, 0, default) ? CurlCode.Ok : LibTestErrorCodes.Failure;
        }

        /// <summary><c>t2313_idle_ping</c>: a standalone PING must get its PONG before the receive answers <c>CURLE_AGAIN</c>.</summary>
        private async ValueTask<CurlCode> IdlePingAsync(CurlEasy easy, Lib2313Server server, int length)
        {
            server.Pair.ServerWrite([0x89, (byte)length, .. Payload.AsSpan(0, length)]);
            CurlWebSocketReceiveResult received = await easy.WebSocketRecvAsync(new byte[16], cancellationToken).ConfigureAwait(false);
            server.Drain();
            if (received != new CurlWebSocketReceiveResult(CurlCode.Again, 0, default) || !IsTheOnlyFrame(server, 0xa, Payload.AsSpan(0, length)))
            {
                Error.Write(string.Create(CultureInfo.InvariantCulture, $"standalone PING of {length} bytes: result {(int)received.Result}, received {received.BytesReceived}, server got {server.ReceivedLength}\n"));
                return LibTestErrorCodes.Failure;
            }

            server.ForgetReceived();
            return CurlCode.Ok;
        }

        /// <summary>Waits up to a hundred times ten milliseconds, reading, until the server has <paramref name="wanted"/> bytes.</summary>
        private async ValueTask WaitForAsync(Lib2313Server server, int wanted)
        {
            for (int round = 0; server.ReceivedLength < wanted && round < 100; round++)
            {
                await clock.WaitAsync(10, cancellationToken).ConfigureAwait(false);
                server.Drain();
            }
        }
    }
}
