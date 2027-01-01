using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that connects for a request, and reports a request that failed before or while connecting.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Opens a connection, or takes a pooled one, and sends <paramref name="plan" /> on it, then
    /// each retry a response asks for - an authentication retry, or a resend without
    /// <c>Expect</c> - on the same connection while it stays open, or on a new one when it
    /// closes. A pooled connection that dies before its response begins is closed and the
    /// request sent again once on a fresh one, as curl 8.21.0 does (BL-336 Notes).
    /// </summary>
    /// <remarks>
    /// The connection is marked reusable when the last response on it persists, and the
    /// end-of-transfer <c>-v</c> line is reported once it is disposed (ADR-0050), after the
    /// final exchange reports the transfer done (ADR-0111). A connect
    /// that fails reports <c>closing connection #N</c> after the connector's own lines, as
    /// curl 8.21.0 does for a failed resolve, a refused dial and a connect timeout (ADR-0105); one the
    /// connector refused before it opened anything (<see cref="ConnectResult.ConnectionNumber" /> -1) does not (ADR-1720).
    /// </remarks>
    /// <param name="plan">The request to send.</param>
    /// <param name="earlier">
    /// The report of the exchange whose response asked for this retry, or
    /// <see langword="null" /> for the first.
    /// </param>
    /// <param name="resentAfterConnectionDied">
    /// Whether this is the resend of a request whose pooled connection died before its response
    /// began, which curl 8.22.0 draws apart from a retry a response asked for.
    /// </param>
    private async ValueTask<TransferResult> ConnectAndExchangeAsync(HttpRequestPlan plan, TransferReport? earlier, bool resentAfterConnectionDied = false)
    {
        if (FailureBeforeConnecting(plan, earlier) is { } failure)
        {
            return failure;
        }

        ConnectTarget target = TargetOf(plan);
        ConnectResult connect = await ConnectAsync(plan, target).ConfigureAwait(false);
        if (connect.Connection is not { } connection)
        {
            ReportRetryWhoseTunnelFailed(plan, connect, earlier, resentAfterConnectionDied);
            if (connect.ConnectionNumber >= 0)
            {
                plan.Context.Events.ReportInfo(HttpConnectionInfoLines.Closing(connect.ConnectionNumber));
            }

            return FailedConnectResult(plan, connect, target, earlier);
        }

        plan.OpenedConnection = true;
        plan.TakeServerCertificateFrom(connect);
        ReportRequestStarted(plan, earlier, resentAfterConnectionDied);

        HttpAttemptOutcome outcome;
        await using (connection.ConfigureAwait(false))
        {
            outcome = await ExchangeOnConnectionAsync(plan, connect, connection, earlier).ConfigureAwait(false);
        }

        if (outcome.Retry is null)
        {
            plan.Progress.ReportTransferDone();
        }

        ReportConnectionEnd(plan.Context, target, connect, outcome);
        return outcome.Retry is { } reconnect
            ? await ConnectAndExchangeAsync(await CountedOnIfResentAsync(reconnect, outcome.DiedBeforeResponse).ConfigureAwait(false), outcome.Result.Report, outcome.DiedBeforeResponse).ConfigureAwait(false)
            : outcome.Result;
    }

    /// <summary>
    /// Reports a retry started when the proxy answered the CONNECT of its failed connect, so it draws
    /// its own meter line. A first request stays unstarted: the runner ends its meter with no newline,
    /// as curl does (BL-6131).
    /// </summary>
    private static void ReportRetryWhoseTunnelFailed(HttpRequestPlan plan, ConnectResult connect, TransferReport? earlier, bool resentAfterConnectionDied)
    {
        if (earlier is not null && connect.ProxyConnectResponseCode != 0)
        {
            ReportRequestStarted(plan, earlier, resentAfterConnectionDied);
        }
    }

    /// <summary>
    /// Gives a request resent on a fresh connection (<paramref name="resentAfterConnectionDied" />)
    /// the plan it goes out with: one whose <c>Authorization</c> is a connection-bound answer, an NTLM
    /// Type 3 message or a Negotiate token, starts its handshake again with the authenticator's first
    /// answer (an NTLM Type 1), since the fresh connection knows nothing of the dead one's handshake
    /// (BL-5121); otherwise <see cref="CountedOnIfResent" />'s.
    /// </summary>
    private async ValueTask<HttpRequestPlan> CountedOnIfResentAsync(HttpRequestPlan retry, bool resentAfterConnectionDied)
    {
        if (!resentAfterConnectionDied || !IsConnectionBoundAnswer(retry.Authorization))
        {
            return CountedOnIfResent(retry, resentAfterConnectionDied);
        }

        (string? first, HttpTransferException? failure) = await CreateFirstAuthorizationAsync(retry.AuthRequest, retry.Options, CancellationToken.None).ConfigureAwait(false);
        return failure is null ? retry.WithHandshakeRestarted(first) : CountedOnIfResent(retry, resentAfterConnectionDied);
    }

    /// <summary>Decides whether an <c>Authorization</c> value is a later leg of NTLM (not Type 1) or Negotiate, which belongs to one connection.</summary>
    private static bool IsConnectionBoundAnswer(string? authorization) =>
        authorization is { } value
        && ((value.StartsWith("NTLM ", StringComparison.Ordinal) && !IsNtlmType1(value))
            || value.StartsWith("Negotiate ", StringComparison.Ordinal));

    /// <summary>
    /// Gives a request sent again on a fresh connection because its reused one died before the
    /// response (<paramref name="resentAfterConnectionDied" />) its <c>Authorization</c> value as
    /// <see cref="IHttpAuthenticator.RepeatAuthorization" /> sends it again, so a Digest answer
    /// counts its nonce on (the same <c>cnonce</c>, <c>nc=00000002</c>), as curl 8.22.0 makes the
    /// answer again for the resend (measured, BL-3874, ADR-0950); <paramref name="retry" /> itself otherwise.
    /// </summary>
    private HttpRequestPlan CountedOnIfResent(HttpRequestPlan retry, bool resentAfterConnectionDied) =>
        resentAfterConnectionDied ? retry.WithAuthorizationSentAgain(RepeatAuthorization(retry)) : retry;

    /// <summary>
    /// Reports the progress of a request now connected: the transfer started for the first, a
    /// resend on a fresh connection for one whose pooled connection died (BL-2200), and a retried
    /// request starting for one a response asked for (<paramref name="earlier" /> set), which curl
    /// 8.21.0 draws on a new progress-meter line (BL-2087).
    /// </summary>
    private static void ReportRequestStarted(HttpRequestPlan plan, TransferReport? earlier, bool resentAfterConnectionDied)
    {
        if (earlier is null)
        {
            plan.Progress.ReportTransferStarted();
        }
        else if (resentAfterConnectionDied)
        {
            plan.Progress.ReportRequestResentOnFreshConnection();
        }
        else
        {
            plan.Progress.ReportRequestRetried();
        }
    }

    /// <summary>
    /// Gives the failure a request meets before it connects: <c>--http3-only</c> with a URL that
    /// is not <c>https://</c> (<see cref="Http3NeedsHttps" />), or a resend whose <c>-T</c> upload
    /// cannot be rewound (<see cref="UploadRewindFailed" />): one marked so
    /// (<see cref="HttpRequestPlan.UploadRewindFailure" />), or a chunked resend to an HTTP/1.0
    /// server (<see cref="IsChunkedResendToHttp10" />) of an upload whose
    /// <see cref="IRewindableUpload.CanRewind" /> says no, as stdin read through a pipe off Windows
    /// is, which curl 8.22.0 fails rewinding before it reaches the exit 25 of
    /// <see cref="ThrowIfChunkedResendToHttp10" /> (upstream test1072 and test1073 as GF-0082 runs
    /// them, ADR-0524, BL-2337); <see langword="null" /> for none.
    /// </summary>
    private static TransferResult? FailureBeforeConnecting(HttpRequestPlan plan, TransferReport? earlier)
    {
        if (plan.Options.Version == HttpVersionPreference.Http3Only && plan.Context.Url.Scheme != "https")
        {
            return Http3NeedsHttps(plan);
        }

        return RewindFailureOf(plan) is { } message ? UploadRewindFailed(plan, message, earlier) : null;
    }

    /// <summary>
    /// Gives the message <paramref name="plan" />'s upload failed to rewind with: the one it is
    /// marked with (<see cref="HttpRequestPlan.UploadRewindFailure" />), or for a chunked resend to an
    /// HTTP/1.0 server of an upload curl could not rewind, <see cref="HttpTransferMessages.UploadSeekFailed" />;
    /// <see langword="null" /> when the upload was rewound or needs no rewind.
    /// </summary>
    private static string? RewindFailureOf(HttpRequestPlan plan) =>
        plan.UploadRewindFailure ?? (IsChunkedResendToHttp10(plan) && CannotRewind(plan.Framing.Body) ? HttpTransferMessages.UploadSeekFailed : null);

    /// <summary>
    /// Tells whether <paramref name="body" /> is a stream whose <see cref="IRewindableUpload.CanRewind" />
    /// says curl could not rewind it.
    /// </summary>
    private static bool CannotRewind(HttpRequestBody? body) =>
        body is StreamBody { Content: IRewindableUpload { CanRewind: false } };

    /// <summary>
    /// Fails <c>--http3-only</c> with a URL that is not <c>https://</c> before connecting: exit 3,
    /// <c>HTTP/3 requested for non-HTTPS URL</c>, as curl.se's ngtcp2 build does (measured, ADR-0144).
    /// </summary>
    private static TransferResult Http3NeedsHttps(HttpRequestPlan plan)
    {
        plan.Context.Events.ReportInfo(HttpTransferMessages.Http3NeedsHttps);
        return FailBeforeConnecting(plan, CurlExitCode.UrlMalformat, HttpTransferMessages.Http3NeedsHttps);
    }

    /// <summary>
    /// Fails <c>--http3-only</c> with <paramref name="exitCode" /> and <paramref name="message" />
    /// before connecting, with no <c>closing connection</c> line, as curl.se's 8.24.0 ngtcp2 build
    /// does (measured, ADR-1720).
    /// </summary>
    private static TransferResult FailBeforeConnecting(HttpRequestPlan plan, CurlExitCode exitCode, string message)
    {
        return TransferResult.Failure(exitCode, message) with
        {
            Report = FailedConnectReport(plan, ConnectResult.Failed(exitCode, message)),
        };
    }

    /// <summary>
    /// Opens the transfer's connection (ADR-0144 section 4, ADR-0172): over QUIC for
    /// <c>--http3-only</c>, whose failure is the transfer's; over QUIC raced against TCP for
    /// <c>--http3</c> (<see cref="RaceQuicAgainstTcpAsync" />); and over TCP for every other
    /// version, for an <c>http://</c> URL and through a SOCKS proxy. A QUIC connection is handed on
    /// as an <see cref="Http3Session" />.
    /// </summary>
    private async ValueTask<ConnectResult> ConnectAsync(HttpRequestPlan plan, ConnectTarget target)
    {
        if (!TriesQuic(plan, target))
        {
            return await plan.Deadline.ConnectAsync(connector, target).ConfigureAwait(false);
        }

        if (plan.Options.Version == HttpVersionPreference.Http3)
        {
            return plan.Options.TriesTcpBeforeQuic
                ? await RaceTcpAgainstQuicAsync(plan, target).ConfigureAwait(false)
                : await RaceQuicAgainstTcpAsync(plan, target).ConfigureAwait(false);
        }

        return await ConnectOverQuicAsync(plan, target).ConfigureAwait(false);
    }

    /// <summary>
    /// Gives the failed connect's result: the connector's own exit code and message. The connector has already decided what
    /// a CONNECT refused under <c>-f</c> ends with, exit 22 or a broken reply's own code (STD-125, BL-7588, ADR-2035).
    /// </summary>
    private TransferResult FailedConnectResult(HttpRequestPlan plan, ConnectResult connect, ConnectTarget target, TransferReport? earlier) =>
        TransferResult.Failure(connect.ExitCode, connect.ErrorMessage!) with
        {
            Report = WithProxyLoginLeftByTunnel(plan, connect, WithWhatIsLeftOf(earlier, plan, FailedConnectReport(plan, connect, target))),
            IsConnectionRefused = connect.IsConnectionRefused,
        };

    // What a CONNECT ended by a 407 leaves of the proxy's login for the handle's next transfer: the challenges when the
    // answer never left, connecting again having failed (BL-7641), else what a refused Digest answer leaves.
    private TransferReport WithProxyLoginLeftByTunnel(HttpRequestPlan plan, ConnectResult connect, TransferReport report) =>
        connect.ProxyRefusingChallenges.Count > 0 && connect.ProxyAuthorizationSent is null && plan.Options.ForwardProxy is { } proxy
            ? WithTunnelChallengesUnanswered(report, proxy, connect.ProxyRefusingChallenges)
            : WithProxyDigestLeftByTunnel(plan, connect, report);

    // The next transfer answers the challenges from a count of 1, so no earlier answer is kept to be sent instead.
    private static TransferReport WithTunnelChallengesUnanswered(TransferReport report, ProxyEndpoint proxy, IReadOnlyList<string> challenges) =>
        report with
        {
            ProxyChallengesLeftUnanswered = new UnansweredProxyChallenges(proxy.Host, proxy.Port, [.. challenges.Select(WithoutConnectionBoundToken)]),
            ProxyDigestAuthorizationSent = null,
        };

    // What a CONNECT refused with a 407 to a Digest answer leaves of the proxy's login for the handle's next transfer, as a
    // forwarded request's 407 does (measured, BL-7609).
    private TransferReport WithProxyDigestLeftByTunnel(HttpRequestPlan plan, ConnectResult connect, TransferReport report) =>
        connect.ProxyRefusingChallenges.Count > 0 && DigestAuthorizationSentBy(connect.ProxyAuthorizationSent) is { } sent
            ? WithRefusedProxyDigest(
                report with { ProxyDigestAuthorizationSent = sent, HoldsProxyDigestNonce = true },
                plan.Options.ForwardProxy,
                heldNonce: true,
                Authenticator.KeepsNonceOfRefusedDigestAnswer,
                [.. connect.ProxyRefusingChallenges])
            : report;

    /// <summary>
    /// Reports a connect that failed: whether it went to a forward proxy, and the transfer's
    /// timings with <c>%{time_pretransfer}</c>, <c>%{time_posttransfer}</c> and
    /// <c>%{time_starttransfer}</c> left unstamped, as curl 8.24.0 leaves them when a transfer fails
    /// before its request phase (ADR-1651, superseding ADR-0075), and whatever connect timings
    /// the connector recorded before it failed, so a refused dial still reports
    /// <c>%{time_namelookup}</c> (measured, ADR-0091). The authentication the transfer started with is reported back,
    /// so a <c>--retry</c> attempt that cannot connect does not make the handle forget it (BL-7591).
    /// </summary>
    private static TransferReport FailedConnectReport(HttpRequestPlan plan, ConnectResult connect, ConnectTarget? target = null)
    {
        long failed = plan.Context.TimeProvider.GetTimestamp();
        return new TransferReport
        {
            UsedProxy = plan.Options.ForwardProxy is not null,
            FailedInTunnelConnect = FailedInHttpProxyTunnel(connect, target),
            ProxyConnectResponseCode = connect.ProxyConnectResponseCode,
            HeaderSize = connect.ProxyConnectHeaderBytes,
            ResponseHeadersStored = connect.ConnectReplyHeadersStored,
            ConnectReplyHeaderCount = connect.ConnectReplyHeadersStored,
            Timings = new TransferTimings(plan.Started, connect.Timings, null, null, null, failed),
            ConnectionCount = connect.BothAttemptsConnectionCount ?? (ReachedAPeer(connect) ? 1 + connect.ReconnectCount : 0),
            PeerCertificates = connect.PeerCertificates,
            // Where no request was made, not even an earlier hop's, what the handle kept of its authentication stays as it
            // was, as curl 8.24.0 keeps it (BL-7591, BL-7614).
            FailedBeforeRequest = plan.Options.RedirectsFollowed == 0,
            AuthSchemePicked = plan.Options.AuthSchemePicked,
            ProxyAuthSchemePicked = plan.Options.ProxyAuthSchemePicked,
            DigestAuthorizationSent = plan.Options.KeptDigestAuthorization,
            ProxyDigestAuthorizationSent = plan.Options.KeptProxyDigestAuthorization,
            HoldsDigestNonce = plan.Options.HoldsDigestNonce,
            HoldsProxyDigestNonce = plan.Options.HoldsProxyDigestNonce,
            DigestStaysAvailable = plan.Options.DigestStaysAvailable,
        };
    }

    // Only an HTTP proxy is sent a CONNECT, so a connect that fails through a SOCKS proxy is not in a tunnel's (BL-7688).
    private static bool FailedInHttpProxyTunnel(ConnectResult connect, ConnectTarget? target) =>
        connect.IsTcpConnectedBeforeFailure && target is { Proxy: { } proxy } && IsHttpProxy(proxy);

    /// <summary>
    /// Gives the report of a connect that failed after an <paramref name="earlier" /> exchange of this transfer, such as
    /// after a 401 or 407 with <c>Connection: close</c>, what curl 8.24.0 still knows of that exchange. Its <c>-w</c>
    /// values stay: status, version, content type, header count and size, request size, connections and resends (BL-7622);
    /// <c>%header{}</c> shows none of its headers. So does its authentication: the answer it sent, the scheme picked for
    /// the answer that never left, and a 401's or a forward proxy's 407's challenges, which curl answers on the handle's
    /// next transfer (BL-7614, BL-7622); a kept NTLM or Negotiate challenge loses its token. A connect that failed in a
    /// tunnel's CONNECT through an HTTP proxy reports no response code, as curl prints <c>000</c> (a SOCKS proxy sends no
    /// CONNECT, so the earlier code stays, BL-7688), and its reply's bytes are added to the header size;
    /// <c>%{http_connect}</c> is that reply's status, or the earlier CONNECT's when none arrived (BL-7639). Once a line
    /// of that reply has ended, <c>%{num_headers}</c> counts its header lines alone, none for a reply with none (BL-7640).
    /// Without an earlier exchange the report is unchanged.
    /// </summary>
    private static TransferReport WithWhatIsLeftOf(TransferReport? earlier, HttpRequestPlan plan, TransferReport failed) =>
        earlier is null
            ? failed
            : failed with
            {
                ResponseCode = failed.FailedInTunnelConnect ? 0 : earlier.ResponseCode,
                ProxyConnectResponseCode = failed.ProxyConnectResponseCode != 0 ? failed.ProxyConnectResponseCode : earlier.ProxyConnectResponseCode,
                HttpVersion = earlier.HttpVersion,
                ContentType = earlier.ContentType,
                FollowedHeaderCount = earlier.HeaderCount,
                ConnectReplyReplacedFollowedHeaders = failed.HeaderSize > 0,
                HeaderSize = earlier.HeaderSize + failed.HeaderSize,
                RequestSize = earlier.RequestSize,
                ConnectionCount = earlier.ConnectionCount + failed.ConnectionCount,
                RedirectCount = plan.RedirectsFollowed - plan.Options.RedirectsFollowed,
                FailedBeforeRequest = false,
                AuthSchemePicked = AuthSchemePickedBy(plan),
                ProxyAuthSchemePicked = plan.ProxyAuthorizationAnswersChallenge ? SchemeOfAuthorization(plan.ProxyAuthorization) : plan.Options.ProxyAuthSchemePicked,
                DigestAuthorizationSent = earlier.DigestAuthorizationSent,
                ProxyDigestAuthorizationSent = earlier.ProxyDigestAuthorizationSent,
                HoldsDigestNonce = earlier.HoldsDigestNonce,
                HoldsProxyDigestNonce = earlier.HoldsProxyDigestNonce,
                ProxyDigestStaysAvailable = earlier.ProxyDigestStaysAvailable,
                DigestStaysAvailable = earlier.DigestStaysAvailable,
                KeepsSentDigestAnswer = earlier.KeepsSentDigestAnswer,
                ChallengesLeftUnanswered = ChallengesOf(earlier, 401, "WWW-Authenticate"),
                ProxyChallengesLeftUnanswered = ProxyChallengesOf(earlier, plan.ForwardProxy) ?? earlier.ProxyChallengesLeftUnanswered,
            };

    private static IReadOnlyList<string> ChallengesOf(TransferReport report, int status, string headerName) =>
        report.ResponseCode == status
            ? [.. report.ResponseHeaders.Where(header => string.Equals(header.Key, headerName, StringComparison.OrdinalIgnoreCase)).Select(header => header.Value.Trim())]
            : [];

    // A CONNECT-UDP attempt that failed says so without the time its TCP connection opened.
    private static int ConnectionCountOf(ConnectResult failed) =>
        failed.IsTcpConnectedBeforeFailure || ReachedAPeer(failed) ? 1 : 0;

    private static UnansweredProxyChallenges? ProxyChallengesOf(TransferReport report, ProxyEndpoint? forwardProxy) =>
        forwardProxy is not null && ChallengesOf(report, 407, "Proxy-Authenticate") is { Count: > 0 } challenges
            ? new UnansweredProxyChallenges(forwardProxy.Host, forwardProxy.Port, [.. challenges.Select(WithoutConnectionBoundToken)])
            : null;

    // An NTLM Type 2 or Negotiate token belongs to the connection that closed, so the next one starts its handshake again.
    private static string WithoutConnectionBoundToken(string challenge)
    {
        string scheme = challenge.Split(' ', 2)[0];
        return scheme.Equals("NTLM", StringComparison.OrdinalIgnoreCase) || scheme.Equals("Negotiate", StringComparison.OrdinalIgnoreCase)
            ? scheme
            : challenge;
    }

    /// <summary>
    /// Whether a failed connect had made a connection curl counts in <c>%{num_connects}</c>: the TCP connect completed before a
    /// TLS or tunnel step failed, or the attempt timed out after the name resolved (STD-145).
    /// </summary>
    private static bool ReachedAPeer(ConnectResult connect) =>
        connect.Timings is { } timings && (timings.Connected is not null || connect.ExitCode == CurlExitCode.OperationTimedOut && timings.NameResolved is not null);
}
