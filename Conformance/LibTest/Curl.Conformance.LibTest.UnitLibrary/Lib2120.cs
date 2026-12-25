using System.Globalization;
using System.Text;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Multi;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib2120.c</c> (cases 2120 and 2121): one transfer on a multi handle whose write callback checks that the body is
/// <c>firstsecondthird</c> (for case 2121, only <c>A</c>s) and pauses the receive side the first time it is called, with
/// a 5000 ms overall timeout (and <c>gzip</c> accepted for case 2121). Each time the multi handle has been performed
/// with the transfer paused, the program unpauses it and, while the transfer runs, polls for 10 ms. A write callback
/// invoked while paused writes <c>write callback invoked while paused</c> on stderr and fails the transfer. A paused
/// transfer that is no longer running writes <c>transfer paused and no longer running</c> and ends with
/// <see cref="LibTestErrorCodes.MajorBad"/>. A finished transfer writes <c>Received N bytes, paused N time</c>; a
/// failing one writes <c>transfer result: N</c> and, as does every other failure, <c>Failed with error N and N bytes,
/// paused N time</c> before the cleanup.
/// </summary>
public sealed class Lib2120 : ILibTest
{
    private const int PollMilliseconds = 10;

    /// <inheritdoc/>
    public string ProgramName => "lib2120";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        return LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));
    }

    /// <summary>The program's body after <c>global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        await using StreamWriter output = LibTestRun.StandardOutputWriter(context);
        var receiver = new PausingReceiver(context.TestNumber, context.StandardError);
        await RunTransferAsync(context, output, steps, library, receiver, cancellationToken).ConfigureAwait(false);
        if (steps.Result != CurlCode.Ok)
        {
            output.Write(string.Create(CultureInfo.InvariantCulture, $"Failed with error {(int)steps.Result} and {receiver.Received} bytes, paused {receiver.Pauses} time\n"));
        }
    }

    private static async ValueTask RunTransferAsync(LibTestContext context, StreamWriter output, LibTestSteps steps, CurlLibrary library, PausingReceiver receiver, CancellationToken cancellationToken)
    {
        if (!steps.EasyInit(library, out CurlEasy? easy))
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            if (steps.MultiInit(library, out CurlMulti? multi))
            {
                await using (multi.ConfigureAwait(false))
                {
                    receiver.Easy = easy;
                    await TransferAsync(context, output, steps, easy, multi, receiver, cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }

    private static async ValueTask TransferAsync(LibTestContext context, StreamWriter output, LibTestSteps steps, CurlEasy easy, CurlMulti multi, PausingReceiver receiver, CancellationToken cancellationToken)
    {
        // Libcurl takes these values without fail, so the easy_setopt macros' jumps to test_cleanup are left out.
        LibTestRun.SetOptionsUnchecked(easy, [(CurlOption.Url, context.Url), (CurlOption.Writefunction, (WriteCallback)receiver.Write), (CurlOption.Writedata, receiver), (CurlOption.TimeoutMs, 5000L)]);
        if (receiver.AcceptsGzip)
        {
            _ = easy.SetOption(CurlOption.AcceptEncoding, "gzip");
        }

        if (steps.MultiAddHandle(multi, easy))
        {
            await PerformUntilDoneAsync(output, steps, multi, receiver, cancellationToken).ConfigureAwait(false);
            _ = multi.RemoveHandle(easy);
        }
    }

    /// <summary>The program's <c>do { ... } while(running)</c> loop, then the verdict of the finished transfer.</summary>
    private static async ValueTask PerformUntilDoneAsync(StreamWriter output, LibTestSteps steps, CurlMulti multi, PausingReceiver receiver, CancellationToken cancellationToken)
    {
        int running;
        do
        {
            (bool goesOn, running) = await steps.MultiPerformAsync(multi, cancellationToken).ConfigureAwait(false);
            if (!goesOn
                || !ContinueAfterPause(output, steps, receiver, running)
                || !await PollWhileRunningAsync(output, steps, multi, running, cancellationToken).ConfigureAwait(false))
            {
                return;
            }
        }
        while (running > 0);

        ReportFinishedTransfer(output, steps, multi, receiver);
    }

    /// <summary>When the write callback paused the transfer: unpauses it, or ends the program when it cannot.</summary>
    private static bool ContinueAfterPause(StreamWriter output, LibTestSteps steps, PausingReceiver receiver, int running)
    {
        if (!receiver.Paused)
        {
            return true;
        }

        if (running == 0)
        {
            output.Write("transfer paused and no longer running\n");
            steps.Result = LibTestErrorCodes.MajorBad;
            return false;
        }

        receiver.Paused = false;
        steps.Result = receiver.Easy!.Pause(CurlPause.Continue);
        if (steps.Result != CurlCode.Ok)
        {
            output.Write("easy_pause errored\n");
            return false;
        }

        return true;
    }

    /// <summary>While the transfer runs: <c>curl_multi_poll</c> for 10 ms; any other answer than success ends the program.</summary>
    private static async ValueTask<bool> PollWhileRunningAsync(StreamWriter output, LibTestSteps steps, CurlMulti multi, int running, CancellationToken cancellationToken)
    {
        if (running == 0)
        {
            return true;
        }

        (CurlMultiCode code, _) = await multi.PollAsync(Memory<CurlWaitSocket>.Empty, PollMilliseconds, cancellationToken).ConfigureAwait(false);
        if (code == CurlMultiCode.Ok)
        {
            return true;
        }

        output.Write(string.Create(CultureInfo.InvariantCulture, $"multi_poll errored: {(int)code}\n"));
        steps.Result = LibTestErrorCodes.MajorBad;
        return false;
    }

    /// <summary>Reads the transfer's done message and writes how many bytes came and how often the transfer paused.</summary>
    private static void ReportFinishedTransfer(StreamWriter output, LibTestSteps steps, CurlMulti multi, PausingReceiver receiver)
    {
        CurlMessage? message = multi.InfoRead(out _);
        if (message is null || message.Type != CurlMultiMessageType.Done)
        {
            output.Write("msg not DONE\n");
            steps.Result = LibTestErrorCodes.MajorBad;
            return;
        }

        steps.Result = message.Result;
        if (steps.Result != CurlCode.Ok)
        {
            output.Write(string.Create(CultureInfo.InvariantCulture, $"transfer result: {(int)steps.Result}\n"));
            return;
        }

        output.Write(string.Create(CultureInfo.InvariantCulture, $"Received {receiver.Received} bytes, paused {receiver.Pauses} time\n"));
    }

    /// <summary><c>struct t2120_ctx</c> with <c>t2120_write</c>.</summary>
    /// <param name="testNumber">The case's number: 2121 expects only <c>A</c>s and accepts <c>gzip</c>.</param>
    /// <param name="error">Where <c>write callback invoked while paused</c> goes.</param>
    public sealed class PausingReceiver(int testNumber, TextWriter error)
    {
        private static readonly byte[] Expected = Encoding.ASCII.GetBytes("firstsecondthird");

        /// <summary>Gets or sets the handle the callback pauses; <c>ctx.easy</c>.</summary>
        public CurlEasy? Easy { get; set; }

        /// <summary>Gets the bytes the callback took; <c>ctx.received</c>.</summary>
        public long Received { get; private set; }

        /// <summary>Gets or sets whether the callback paused the transfer and the program has not unpaused it; <c>ctx.paused</c>.</summary>
        public bool Paused { get; set; }

        /// <summary>Gets how often the callback paused the transfer; <c>ctx.pauses</c>.</summary>
        public int Pauses { get; private set; }

        /// <summary>Gets whether the case (2121) asks for <c>gzip</c> and expects <c>A</c>s.</summary>
        public bool AcceptsGzip => testNumber == 2121;

        /// <summary><c>t2120_write</c>: checks the bytes, takes them and pauses the receive side the first time.</summary>
        /// <param name="data">The body bytes.</param>
        /// <returns>The byte count, or <see cref="WriteCallbackResult.Error"/>.</returns>
        public long Write(ReadOnlySpan<byte> data)
        {
            if (Paused)
            {
                error.Write("write callback invoked while paused\n");
                return WriteCallbackResult.Error;
            }

            for (int index = 0; index < data.Length; index++)
            {
                if (!IsExpected(Received + index, data[index]))
                {
                    return WriteCallbackResult.Error;
                }
            }

            Received += data.Length;
            return Pauses == 0 && !PauseReceiving() ? WriteCallbackResult.Error : data.Length;
        }

        private bool IsExpected(long position, byte value) =>
            AcceptsGzip ? value == (byte)'A' : position < Expected.Length && value == Expected[position];

        private bool PauseReceiving()
        {
            Paused = true;
            Pauses++;
            return Easy!.Pause(CurlPause.Receive) == CurlCode.Ok;
        }
    }
}
