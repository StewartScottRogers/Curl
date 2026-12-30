using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that connects over QUIC, racing it against TCP for --http3.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Connects over QUIC as an <see cref="Http3Session" />, which a pooling connector shares
    /// between the transfers to the origin, each on a request stream of its own (BL-735).
    /// </summary>
    private ValueTask<ConnectResult> ConnectOverQuicAsync(HttpRequestPlan plan, ConnectTarget target, CancellationToken abandoned = default, HttpTransferDeadline.FirstRaceAttempt? firstAttempt = null) =>
        plan.Deadline.ConnectMultiplexedSessionAsync(connector, target, quic => new Http3Session(quic), abandoned, firstAttempt);

    /// <summary>
    /// Races QUIC against TCP for <c>--http3</c> as curl's ngtcp2 build does
    /// (<c>lib/cf-https-connect.c</c>, ADR-0144 section 4): the TCP connect starts when the QUIC
    /// connect fails or <see cref="UntilTcpMayStartAsync" /> says so; the first to connect carries the transfer
    /// and the other is cancelled, its connection disposed should it still complete; both share one
    /// <c>--connect-timeout</c>. When both fail the transfer fails as <see cref="AfterQuicFailed" /> says.
    /// </summary>
    private async ValueTask<ConnectResult> RaceQuicAgainstTcpAsync(HttpRequestPlan plan, ConnectTarget target)
    {
        QuicConnectProgress progress = new();
        InfoLineStoppingTransferEvents events = new(target.Events, TimedOutLinePrefix);
        target = target with { Events = events, QuicConnectProgress = progress };
        using CancellationTokenSource quicAbandoned = new();
        using CancellationTokenSource tcpAbandoned = new();
        long started = plan.Deadline.Timestamp;
        Task<ConnectResult> quic = ConnectOverQuicAsync(plan, target, quicAbandoned.Token).AsTask();
        await UntilTcpMayStartAsync(plan, quic, progress).ConfigureAwait(false);
        bool quicEndedAlone = quic.IsCompleted;
        if (quicEndedAlone && EndsTheRaceAlone(plan, target, await quic.ConfigureAwait(false)))
        {
            return quic.Result;
        }

        Task<ConnectResult> tcp = plan.Deadline.ConnectAsync(connector, target with { RaceStarted = started }, tcpAbandoned.Token, new(quic, started)).AsTask();
        ConnectResult raced = await FirstConnectionAsync(
            quic,
            quicAbandoned,
            tcp,
            tcpAbandoned,
            (quicResult, tcpResult, tcpFailedFirst) => AfterQuicFailed(target, quicResult, tcpResult, quicEndedAlone, tcpFailedFirst && !events.ReportedTryingAfterFailedToConnect)).ConfigureAwait(false);
        return NamingTheWrittenTimeout(events, raced);
    }

    /// <summary>
    /// What <c>--http3</c> gives when both attempts failed: the exit code <see cref="ExitCodeOfBothFailed" /> picks, with TCP's message when
    /// <paramref name="tcpErrorStands" /> - it failed first while both were running, and QUIC tried no further address
    /// after it (BL-7342) - or QUIC had failed before TCP started, and QUIC's message otherwise (measured with curl
    /// 8.24.0, BL-7129, ADR-1781, BL-7280, ADR-1852), listing the certificates the QUIC attempt refused (BL-7102). Through
    /// a proxy the message is the TCP attempt's, and both attempts' connections and reply
    /// bytes count (measured with curl 8.24.0 in every way a proxy can break both tunnels, BL-7603, ADR-2039). An attempt the
    /// connector refused before opening anything, as <c>--masque</c> refuses TCP and <c>--ssh-jump</c> QUIC, leaves the
    /// other's result as it is (ADR-1813).
    /// </summary>
    internal static ConnectResult AfterQuicFailed(ConnectTarget target, ConnectResult quicResult, ConnectResult tcpResult, bool quicEndedAlone, bool tcpErrorStands)
    {
        if (tcpResult.IsRefusedBeforeOpening)
        {
            return quicResult;
        }

        if (quicResult.IsRefusedBeforeOpening)
        {
            return tcpResult;
        }

        CurlExitCode exitCode = ExitCodeOfBothFailed(quicResult, tcpResult);
        return target.Proxy is null
            ? ConnectResult.Failed(exitCode, (quicEndedAlone || tcpErrorStands ? tcpResult : quicResult).ErrorMessage!, tcpResult.Timings, tcpResult.ConnectionNumber)
                .WithPeerCertificates(quicResult.PeerCertificates.Count > 0 ? quicResult.PeerCertificates : tcpResult.PeerCertificates)
            : tcpResult.WithFirstAttempt(quicResult, exitCode, ConnectionCountOf(quicResult) + ConnectionCountOf(tcpResult));
    }

    // The QUIC attempt's exit code, unless the transfer's own clock ended the TCP one: -m, or --connect-timeout in the TLS
    // handshake, which curl ends with 28 itself. A --connect-timeout that ends the wait for the CONNECT reply is the TCP
    // attempt's alone, "Proxy CONNECT aborted due to timeout", and leaves QUIC's code (measured with curl 8.24.0, BL-7627).
    private static CurlExitCode ExitCodeOfBothFailed(ConnectResult quicResult, ConnectResult tcpResult) =>
        tcpResult.ExitCode == CurlExitCode.OperationTimedOut && tcpResult.ErrorMessage!.StartsWith(TimedOutLinePrefix, StringComparison.Ordinal)
            ? tcpResult.ExitCode
            : quicResult.ExitCode;

    /// <summary>
    /// Races TCP against QUIC for <c>--http3</c> with TCP as the preferred first attempt, as curl
    /// 8.21.0 does for an <c>--alt-svc</c> entry naming the origin itself with <c>h2</c> or
    /// <c>h1</c> (<c>cf_hc_get_pref_alpn</c>, BL-948): <see cref="RaceQuicAgainstTcpAsync" /> with the
    /// two attempts swapped, so the QUIC connect starts when the TCP connect fails or
    /// <see cref="UntilQuicMayStartAsync" /> says so, and when both fail the transfer fails with the TCP
    /// attempt's result, the first attempt's, as curl's <c>cf_hc_connect</c> reports it, unless the connector refused it
    /// before opening anything (ADR-1813).
    /// Both attempts get one target naming the TCP attempt's version (<see cref="ConnectTarget.TcpFirstAttemptVersion" />),
    /// so a connector can write the <c>[HTTPS-CONNECT]</c> lines of the race (BL-1360).
    /// </summary>
    private async ValueTask<ConnectResult> RaceTcpAgainstQuicAsync(HttpRequestPlan plan, ConnectTarget target)
    {
        TcpConnectProgress progress = new();
        InfoLineStoppingTransferEvents events = new(target.Events, TimedOutLinePrefix);
        target = target with { Events = events, TcpFirstAttemptVersion = plan.Options.TcpFirstAttemptVersion, TcpConnectProgress = progress };
        using CancellationTokenSource quicAbandoned = new();
        using CancellationTokenSource tcpAbandoned = new();
        long started = plan.Deadline.Timestamp;
        Task<ConnectResult> tcp = plan.Deadline.ConnectAsync(connector, target, tcpAbandoned.Token).AsTask();
        await UntilQuicMayStartAsync(plan, tcp, progress).ConfigureAwait(false);
        if (tcp.IsCompleted && EndsTheRaceAlone(plan, target, await tcp.ConfigureAwait(false)))
        {
            return tcp.Result;
        }

        Task<ConnectResult> quic = ConnectOverQuicAsync(plan, target, quicAbandoned.Token, new(tcp, started)).AsTask();
        ConnectResult raced = await FirstConnectionAsync(
            tcp,
            tcpAbandoned,
            quic,
            quicAbandoned,
            static (tcpResult, quicResult, _) => tcpResult.IsRefusedBeforeOpening ? quicResult : tcpResult).ConfigureAwait(false);
        return NamingTheWrittenTimeout(events, raced);
    }

    // Each attempt -m ends reports its own timed-out line, the connector's or the deadline's. curl writes one for the
    // race, and its error is that line (measured, BL-7299).
    private const string TimedOutLinePrefix = "Connection timed out after ";

    private static ConnectResult NamingTheWrittenTimeout(InfoLineStoppingTransferEvents events, ConnectResult raced) =>
        events.WrittenOnceLine is { } line && raced.ErrorMessage?.StartsWith(TimedOutLinePrefix, StringComparison.Ordinal) == true
            ? raced.WithErrorMessage(line)
            : raced;

    // True when the first attempt's end leaves nothing for the second: it connected, or it used up --connect-timeout or -m.
    // curl 8.24.0 then opens nothing more and, for --connect-timeout, says so (measured, BL-7280); for -m only when it had
    // passed before the first attempt began, which then words it as --connect-timeout's (measured, BL-7279).
    private static bool EndsTheRaceAlone(HttpRequestPlan plan, ConnectTarget target, ConnectResult firstResult)
    {
        bool isTimedOut = firstResult.ExitCode == CurlExitCode.OperationTimedOut;
        if (isTimedOut && (!plan.Deadline.Token.IsCancellationRequested || firstResult.ErrorMessage!.StartsWith("Connection timeout after ", StringComparison.Ordinal)))
        {
            target.Events.ReportInfo("Connection time-out");
        }

        return isTimedOut || firstResult.Connection is not null;
    }

    /// <summary>
    /// Waits for the first of two attempts to connect, cancels the other and disposes the connection it may still open. When
    /// both fail, gives what <paramref name="bothFailed" /> makes of the first attempt's failure, the second's and whether the
    /// second failed first; two that fail together count as the first attempt failing first. A cancelled transfer leaves neither attempt running.
    /// </summary>
    private static async ValueTask<ConnectResult> FirstConnectionAsync(
        Task<ConnectResult> first,
        CancellationTokenSource firstAbandoned,
        Task<ConnectResult> second,
        CancellationTokenSource secondAbandoned,
        Func<ConnectResult, ConnectResult, bool, ConnectResult> bothFailed)
    {
        Task<ConnectResult> decided = DecideTheRaceAsync(first, firstAbandoned, second, secondAbandoned, bothFailed);
        await ((Task)decided).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!decided.IsCompletedSuccessfully)
        {
            await AbandonAsync(first, firstAbandoned).ConfigureAwait(false);
            await AbandonAsync(second, secondAbandoned).ConfigureAwait(false);
        }

        return await decided.ConfigureAwait(false);
    }

    internal static async Task<ConnectResult> DecideTheRaceAsync(
        Task<ConnectResult> first,
        CancellationTokenSource firstAbandoned,
        Task<ConnectResult> second,
        CancellationTokenSource secondAbandoned,
        Func<ConnectResult, ConnectResult, bool, ConnectResult> bothFailed)
    {
        bool secondEndedFirst = await Task.WhenAny(first, second).ConfigureAwait(false) == second;
        if (secondEndedFirst && (await second.ConfigureAwait(false)).Connection is not null)
        {
            await AbandonAsync(first, firstAbandoned).ConfigureAwait(false);
            return second.Result;
        }

        ConnectResult firstResult = await first.ConfigureAwait(false);
        if (firstResult.Connection is not null)
        {
            await AbandonAsync(second, secondAbandoned).ConfigureAwait(false);
            return firstResult;
        }

        ConnectResult secondResult = await second.ConfigureAwait(false);
        return secondResult.Connection is not null ? secondResult : bothFailed(firstResult, secondResult, secondEndedFirst);
    }

    private static async Task AbandonAsync(Task<ConnectResult> attempt, CancellationTokenSource abandoned)
    {
        await abandoned.CancelAsync().ConfigureAwait(false);
        _ = DisposeLosingAttemptAsync(attempt);
    }

    /// <summary>
    /// The head start QUIC has over TCP: the happy-eyeballs timeout, plus <see cref="QuicColdStartAllowance" />
    /// for the first QUIC attempt of the process only (BL-5660, ADR-1326).
    /// </summary>
    private TimeSpan HeadStartOfFirstQuicAttempt(HttpRequestPlan plan) =>
        QuicColdStartAllowance > TimeSpan.Zero && QuicColdStart.TryTakeColdStart()
            ? plan.Options.HappyEyeballsTimeout + QuicColdStartAllowance
            : plan.Options.HappyEyeballsTimeout;

    /// <summary>
    /// Waits until the QUIC attempt completes or TCP may start beside it: half the happy-eyeballs timeout after QUIC sent
    /// its ClientHello when the server has answered nothing (curl's soft timeout, measured with 8.24.0, BL-7280, ADR-1852),
    /// and the whole head start (<see cref="HeadStartOfFirstQuicAttempt" />) otherwise.
    /// </summary>
    private async Task UntilTcpMayStartAsync(HttpRequestPlan plan, Task quic, QuicConnectProgress progress)
    {
        using CancellationTokenSource waited = new();
        Task headStart = Task.Delay(HeadStartOfFirstQuicAttempt(plan), plan.Context.TimeProvider, waited.Token);
        await Task.WhenAny(quic, headStart, progress.ClientHelloSent).ConfigureAwait(false);
        Task noAnswer = Task.Delay(plan.Options.HappyEyeballsTimeout / 2, plan.Context.TimeProvider, waited.Token);
        await Task.WhenAny(quic, headStart, noAnswer).ConfigureAwait(false);
        if (progress.HasServerAnswered)
        {
            await Task.WhenAny(quic, headStart).ConfigureAwait(false);
        }

        await waited.CancelAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Waits until the TCP attempt that goes first completes or QUIC may start beside it: half the happy-eyeballs timeout
    /// after the start when the server has sent nothing (curl's soft timeout, measured with 8.24.0, BL-7297), and the
    /// whole timeout otherwise.
    /// </summary>
    private static async Task UntilQuicMayStartAsync(HttpRequestPlan plan, Task tcp, TcpConnectProgress progress)
    {
        using CancellationTokenSource waited = new();
        TimeSpan timeout = plan.Options.HappyEyeballsTimeout;
        Task whole = Task.Delay(timeout, plan.Context.TimeProvider, waited.Token);
        await Task.WhenAny(tcp, Task.Delay(timeout / 2, plan.Context.TimeProvider, waited.Token)).ConfigureAwait(false);
        if (!progress.IsAwaitingFirstData)
        {
            await Task.WhenAny(tcp, whole).ConfigureAwait(false);
        }

        await waited.CancelAsync().ConfigureAwait(false);
    }

    /// <summary>Disposes the connection a connect that lost the race opens anyway.</summary>
    private static async Task DisposeLosingAttemptAsync(Task<ConnectResult> attempt)
    {
        await ((Task)attempt).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (attempt.IsCompletedSuccessfully && attempt.Result.Connection is { } connection)
        {
            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Decides whether the transfer tries QUIC: <c>--http3</c> or <c>--http3-only</c> with an
    /// <c>https://</c> URL, no Unix domain socket, and no proxy or an HTTP or HTTPS one, which
    /// the connector tunnels QUIC through with CONNECT-UDP (BL-942).
    /// </summary>
    private static bool TriesQuic(HttpRequestPlan plan, ConnectTarget target) =>
        plan.Options.Version is HttpVersionPreference.Http3 or HttpVersionPreference.Http3Only
            && target.UseTls
            && (plan.Options.ForwardProxy is null || IsHttpProxy(plan.Options.ForwardProxy))
            && !plan.Options.OverUnixSocket;
}
