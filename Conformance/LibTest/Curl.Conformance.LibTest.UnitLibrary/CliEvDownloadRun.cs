using System.Globalization;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Multi;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// One run of <c>cli_ev_download.c</c> after its command line was read: the sockets its socket callback keeps
/// (at most 8) and the deadline its timer callback sets, the round trip that waits on them and hands each socket and the
/// elapsed timer to <c>curl_multi_socket_action</c>, the serial transfers and the final drain of the connections'
/// shutdowns, with the <c>[t-N]</c> and <c>[ev]</c> lines it writes on stderr.
/// </summary>
/// <param name="context">The program's context.</param>
/// <param name="timeProvider">The program's clock source, for the timer deadline and the time limits.</param>
/// <param name="arguments">The program's settings.</param>
public sealed class CliEvDownloadRun(LibTestContext context, TimeProvider timeProvider, CliEvDownloadArguments arguments)
{
    private const int MaximumSockets = 8;
    private const int IdleWaitMilliseconds = 100;
    private const int DrainMilliseconds = 5000;
    private const int GlobalInitFailed = 3;

    private readonly LibTestClock clock = new(timeProvider);
    private readonly List<(CurlSocket Socket, CurlPoll What)> sockets = [];
    private long timerMilliseconds = -1;
    private long timerStarted;

    /// <summary>The body after <c>curl_global_init</c>: the multi handle, the transfers, the drain and cleanup.</summary>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfers.</param>
    /// <returns>The exit code the program returns.</returns>
    public async Task<int> TestAsync(CurlLibrary library, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(library);
        if (library.IsCleanedUp)
        {
            context.StandardError.Write("curl_multi_init() failed\n");
            return GlobalInitFailed;
        }

        CurlMulti multi = library.MultiInit()!;
        await using (multi.ConfigureAwait(false))
        {
            _ = multi.SetOption(CurlMultiOption.SocketFunction, (CurlMultiSocketCallback)SocketCallback);
            _ = multi.SetOption(CurlMultiOption.TimerFunction, (CurlMultiTimerCallback)TimerCallback);
            return await DownloadAsync(library, multi, cancellationToken).ConfigureAwait(false);
        }
    }

    private int SocketCallback(CurlEasy easy, CurlSocket socket, CurlPoll what, object? socketState)
    {
        int index = sockets.FindIndex(entry => entry.Socket == socket);
        if (what == CurlPoll.Remove)
        {
            // ev_dl_socket_cb moves the last socket into the removed one's place.
            if (index >= 0)
            {
                sockets[index] = sockets[^1];
                sockets.RemoveAt(sockets.Count - 1);
            }
        }
        else if (index < 0 && sockets.Count >= MaximumSockets)
        {
            context.StandardError.Write("[ev] too many sockets to track\n");
            return -1;
        }
        else if (index < 0)
        {
            sockets.Add((socket, what));
        }
        else
        {
            sockets[index] = (socket, what);
        }

        context.StandardError.Write($"[ev] socket fd={socket.Handle} what={(int)what}, tracking {sockets.Count}\n");
        return 0;
    }

    private int TimerCallback(CurlMulti multi, long timeoutMilliseconds)
    {
        timerMilliseconds = timeoutMilliseconds;
        timerStarted = timeoutMilliseconds >= 0 ? clock.Now() : timerStarted;
        return 0;
    }

    private async Task<int> DownloadAsync(CurlLibrary library, CurlMulti multi, CancellationToken cancellationToken)
    {
        int result = 0;
        int watched = 0;
        for (long index = 0; index < arguments.TransferCount && result == 0; index++)
        {
            (result, bool aborted) = await TransferAsync(library, multi, index, cancellationToken).ConfigureAwait(false);
            if (aborted)
            {
                return result;
            }

            watched += sockets.Count > 0 ? 1 : 0;
        }

        await DrainAsync(multi, cancellationToken).ConfigureAwait(false);
        context.StandardError.Write($"[ev] final: watched={watched} socks_left={sockets.Count}\n");
        return result;
    }

    // Drives the remaining shutdowns via socket events, for at most five seconds.
    private async Task DrainAsync(CurlMulti multi, CancellationToken cancellationToken)
    {
        long started = clock.Now();
        while (sockets.Count > 0 && clock.DifferenceMilliseconds(clock.Now(), started) < DrainMilliseconds
            && await RoundTripAsync(multi, cancellationToken).ConfigureAwait(false) == CurlMultiCode.Ok)
        {
        }
    }

    // One transfer: its result, and whether the program ends there (a failure of its own, as the C program's goto cleanup).
    private async Task<(int Result, bool Aborted)> TransferAsync(CurlLibrary library, CurlMulti multi, long index, CancellationToken cancellationToken)
    {
        string label = $"[t-{index.ToString(CultureInfo.InvariantCulture)}]";
        CurlEasy? easy = library.IsCleanedUp ? null : library.EasyInit();
        if (easy is null)
        {
            context.StandardError.Write($"{label} FAILED setup\n");
            return (1, true);
        }

        await using (easy.ConfigureAwait(false))
        {
            SetOptions(easy);
            _ = multi.AddHandle(easy);
            context.StandardError.Write($"{label} STARTED\n");
            _ = await multi.SocketActionAsync(CurlMultiSockets.Timeout, CurlSocketSelect.None, cancellationToken).ConfigureAwait(false);
            (int result, bool completed) = await WaitForCompletionAsync(multi, label, cancellationToken).ConfigureAwait(false);
            _ = multi.RemoveHandle(easy);
            if (completed)
            {
                // The transfer is over and its connection may not be reused: a shutdown that could not finish needs its socket watched.
                context.StandardError.Write($"{label} sockets tracked after done: {sockets.Count}\n");
            }

            return (result, !completed);
        }
    }

    private void SetOptions(CurlEasy easy)
    {
        _ = easy.SetOption(CurlOption.Url, arguments.Url);
        _ = easy.SetOption(CurlOption.Writefunction, (WriteCallback)LibTestUtilities.ThrowawayWrite);
        _ = easy.SetOption(CurlOption.ForbidReuse, 1L);
        _ = easy.SetOption(CurlOption.Verbose, 1L);
        if (arguments.ResponseTimeoutMilliseconds != 0)
        {
            _ = easy.SetOption(CurlOption.ServerResponseTimeoutMs, arguments.ResponseTimeoutMilliseconds);
        }

        if (arguments.CertificateFile is not null)
        {
            _ = easy.SetOption(CurlOption.Cainfo, arguments.CertificateFile);
        }
    }

    // The round trips until the transfer's done message: its result, and whether it completed (a multi failure or the time limit does not).
    private async Task<(int Result, bool Completed)> WaitForCompletionAsync(CurlMulti multi, string label, CancellationToken cancellationToken)
    {
        long started = clock.Now();
        while (true)
        {
            if (await RoundTripAsync(multi, cancellationToken).ConfigureAwait(false) != CurlMultiCode.Ok)
            {
                context.StandardError.Write($"{label} multi failure\n");
                return (1, false);
            }

            if (multi.InfoRead(out _) is { Type: CurlMultiMessageType.Done } message)
            {
                context.StandardError.Write($"{label} FINISHED with result {(int)message.Result}\n");
                return ((int)message.Result, true);
            }

            if (clock.DifferenceMilliseconds(clock.Now(), started) > arguments.TestTimeoutMilliseconds)
            {
                context.StandardError.Write($"{label} transfer timed out\n");
                return (1, false);
            }
        }
    }

    // ev_dl_roundtrip: waits for socket events or the timer, then feeds libcurl the sockets and the elapsed timer. The
    // managed multi handle's sockets are no descriptors select() could wait on, so the wait is curl_multi_wait, and every
    // socket the callback tracks is handed over with the events it asked for.
    private async Task<CurlMultiCode> RoundTripAsync(CurlMulti multi, CancellationToken cancellationToken)
    {
        _ = await multi.WaitAsync(Memory<CurlWaitSocket>.Empty, WaitMilliseconds(), cancellationToken).ConfigureAwait(false);
        CurlMultiCode code = await ActOnSocketsAsync(multi, cancellationToken).ConfigureAwait(false);
        return code != CurlMultiCode.Ok ? code : await ActOnTimerAsync(multi, cancellationToken).ConfigureAwait(false);
    }

    // At most 100 ms, and no longer than the timer has left.
    private int WaitMilliseconds() =>
        timerMilliseconds < 0 ? IdleWaitMilliseconds : (int)Math.Min(IdleWaitMilliseconds, Math.Max(0, timerMilliseconds - clock.DifferenceMilliseconds(clock.Now(), timerStarted)));

    // The callbacks change the socket table while the sockets are dispatched, so the table is copied first.
    private async Task<CurlMultiCode> ActOnSocketsAsync(CurlMulti multi, CancellationToken cancellationToken)
    {
        foreach ((CurlSocket socket, CurlPoll what) in sockets.ToArray())
        {
            CurlSocketSelect events = EventsOf(what);
            CurlMultiCode code = events == CurlSocketSelect.None ? CurlMultiCode.Ok : (await multi.SocketActionAsync(socket, events, cancellationToken).ConfigureAwait(false)).Code;
            if (code != CurlMultiCode.Ok)
            {
                return code;
            }
        }

        return CurlMultiCode.Ok;
    }

    private async Task<CurlMultiCode> ActOnTimerAsync(CurlMulti multi, CancellationToken cancellationToken)
    {
        if (timerMilliseconds < 0 || clock.DifferenceMilliseconds(clock.Now(), timerStarted) < timerMilliseconds)
        {
            return CurlMultiCode.Ok;
        }

        timerMilliseconds = -1;
        return (await multi.SocketActionAsync(CurlMultiSockets.Timeout, CurlSocketSelect.None, cancellationToken).ConfigureAwait(false)).Code;
    }

    private static CurlSocketSelect EventsOf(CurlPoll what) =>
        ((what & CurlPoll.In) != 0 ? CurlSocketSelect.In : CurlSocketSelect.None) | ((what & CurlPoll.Out) != 0 ? CurlSocketSelect.Out : CurlSocketSelect.None);
}
