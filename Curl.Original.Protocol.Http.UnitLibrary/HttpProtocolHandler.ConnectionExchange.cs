using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that runs the exchanges on one connection, its retries and its HTTP/2 or HTTP/3 session.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// How long ending the stream of a failed or timed-out transfer may wait for a peer that
    /// has stopped taking what is written (ADR-1421).
    /// </summary>
    private static readonly TimeSpan StreamCleanupLimit = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Sends <paramref name="plan" /> on <paramref name="connection" />, then each retry that
    /// may go on the same connection; then marks the connection reusable when the last
    /// response is reported left intact - it persists, or it is an HTTP/1.0 keep-alive body the
    /// server closed, which the pool then finds dead as curl does (ADR-0112) - or reports that a
    /// pooled connection that died is being given up. A connection that speaks HTTP/2
    /// (<see cref="StreamSessionOf" />) carries each request on a stream of its own; its
    /// <see cref="Http2Session" /> is handed to the connection, which keeps it for the next
    /// transfer when pooled and sends its closing GOAWAY when it closes, or, on a connection
    /// that holds no session, the GOAWAY is sent here (BL-817). An HTTP/3 connection is marked
    /// reusable while its session takes new requests (BL-735).
    /// </summary>
    private async ValueTask<HttpAttemptOutcome> ExchangeOnConnectionAsync(
        HttpRequestPlan plan,
        ConnectResult connect,
        IConnection connection,
        TransferReport? earlier)
    {
        if (RefusesAbsoluteFormHost(plan))
        {
            return AbsoluteFormTargetUnbuilt(plan, connect);
        }

        if (HttpTimeConditionLimit.Refuses(plan.Context.TimeCondition, OperatingSystem.IsWindows()))
        {
            connection.MarkReusable();
            return TimeValueRefused(plan, connect);
        }

        IHttpStreamSession? streams = StreamSessionOf(plan, connect, connection);
        Http2Session? unheldSession = UnheldHttp2Session(streams, connection);
        (HttpAttemptOutcome outcome, Http2Session? upgradedSession) = await ExchangeWithRetriesAsync(plan, connect, connection, earlier, streams).ConfigureAwait(false);
        unheldSession ??= UnheldHttp2Session(upgradedSession, connection);
        IHttpStreamSession? used = streams ?? upgradedSession;
        outcome.RanOnMultiplexedStream = used is not null;
        outcome.RanOnHttp3Stream = used is Http3Session;
        SkipClosingGoAwayWhenGivenUp(outcome, used);
        SettleConnection(plan, connection, used, outcome);
        await ShutDownAsync(unheldSession).ConfigureAwait(false);
        return outcome;
    }

    /// <summary>
    /// Hands an HTTP/2 session to its connection to hold (BL-817), and gives it back when the
    /// connection holds none, so the handler sends its closing GOAWAY itself; gives
    /// <see langword="null" /> for any other session, or none.
    /// </summary>
    private static Http2Session? UnheldHttp2Session(IHttpStreamSession? streams, IConnection connection) =>
        streams is Http2Session http2 && !connection.TryHoldSession(http2) ? http2 : null;

    /// <summary>Has an HTTP/2 session on a connection given up after five refused streams close without its GOAWAY (BL-3838).</summary>
    private static void SkipClosingGoAwayWhenGivenUp(HttpAttemptOutcome outcome, IHttpStreamSession? session)
    {
        if (outcome.GaveUpOnRefusedStream && session is Http2Session http2)
        {
            http2.SkipClosingGoAway();
        }
    }

    /// <summary>Sends the closing GOAWAY of a session no connection holds, if there is one.</summary>
    private static ValueTask ShutDownAsync(Http2Session? unheldSession) =>
        unheldSession?.ShutDownAsync(CancellationToken.None) ?? ValueTask.CompletedTask;

    /// <summary>
    /// Runs <paramref name="cleanup" /> under a token that cancels after
    /// <see cref="StreamCleanupLimit" /> on <paramref name="timeProvider" />, and gives it up
    /// then: the transfer has its outcome, and a peer that has stopped reading must not keep it
    /// from ending (BL-6006). Any other cancellation goes to the caller. Nothing runs, and no
    /// timer starts, when there is no <paramref name="stream" />, as over HTTP/1.x.
    /// </summary>
    private static async ValueTask WithinStreamCleanupLimitAsync(IHttpStreamConnection? stream, TimeProvider timeProvider, Func<CancellationToken, ValueTask> cleanup)
    {
        if (stream is null)
        {
            return;
        }

        using CancellationTokenSource limit = new(StreamCleanupLimit, timeProvider);
        try
        {
            await cleanup(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            // The peer is not taking the frames. A write cut off part way leaves its session taking no new stream.
        }
    }

    /// <summary>
    /// Marks the connection reusable when it can carry the next transfer
    /// (<see cref="CarriesNextTransfer" />), so a pool keeps it (BL-735), or reports that a pooled connection that died is being given up.
    /// </summary>
    private static void SettleConnection(HttpRequestPlan plan, IConnection connection, IHttpStreamSession? streams, HttpAttemptOutcome outcome)
    {
        if (CarriesNextTransfer(streams, outcome))
        {
            connection.MarkReusable();
        }
        else if (outcome.DiedBeforeResponse)
        {
            plan.Context.Events.ReportInfo(HttpConnectionInfoLines.ConnectionDiedRetrying(outcome.RetryCount));
            HttpExchangeLog.For(plan.Context.DiagnosticLog, streams).RetryingOnFreshConnection(outcome.RetryCount);
        }
    }

    /// <summary>
    /// Tells whether the connection can carry the next transfer: its response is reported left
    /// intact, or only its stream ended (<see cref="HttpAttemptOutcome.EndedOnlyItsStream" />,
    /// BL-5976, BL-5977, BL-5978, BL-5983); over HTTP/3, or after only its stream ended, the session must
    /// also still take new streams.
    /// </summary>
    private static bool CarriesNextTransfer(IHttpStreamSession? streams, HttpAttemptOutcome outcome) =>
        outcome.EndedOnlyItsStream
            ? (streams as Http2Session)?.AcceptsNewStreams ?? ((Http3Session)streams!).AcceptsNewStreams
            : outcome.ReportsLeftIntact && streams is not Http3Session { AcceptsNewStreams: false };

    /// <summary>
    /// Ends the stream of an exchange that timed out, that <c>-f</c> failed, or, over HTTP/3,
    /// that <c>--max-filesize</c> or a failed write ended: an HTTP/2 stream is reset
    /// (<see cref="Http2StreamConnection.ResetUnlessEndedBothWaysAsync" />); an HTTP/3
    /// stream is cancelled (<see cref="Http3StreamConnection.CancelUnlessEndedBothWaysAsync" />)
    /// and its transfer marked done, curl's <c>--trace-config http/3</c> lines included
    /// (BL-5978, BL-5983, BL-5996); nothing on any other connection.
    /// </summary>
    private static async ValueTask EndGivenUpStreamAsync(IHttpStreamConnection? stream, ConnectResult connect, CancellationToken cancellationToken)
    {
        if (stream is Http3StreamConnection http3)
        {
            await http3.CancelUnlessEndedBothWaysAsync(cancellationToken).ConfigureAwait(false);
            ReportTransferDone(http3, connect);
        }
        else if (stream is Http2StreamConnection http2)
        {
            await http2.ResetUnlessEndedBothWaysAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Ends the stream of an exchange that timed out (<see cref="EndGivenUpStreamAsync" />),
    /// giving up after <see cref="StreamCleanupLimit" />.
    /// </summary>
    private static ValueTask EndTimedOutStreamAsync(IHttpStreamConnection? stream, ConnectResult connect, TimeProvider timeProvider) =>
        WithinStreamCleanupLimitAsync(stream, timeProvider, cleanup => EndGivenUpStreamAsync(stream, connect, cleanup));

    /// <summary>
    /// Ends what a failed exchange leaves open of its stream (<see cref="EndFailedStreamAsync" />),
    /// giving up after <see cref="StreamCleanupLimit" />. The transfer has already failed, so
    /// none of this is cancelled with the transfer's token: one that fires meanwhile would
    /// replace the failure with a cancellation and leave the transfer not marked done
    /// (BL-5998).
    /// </summary>
    private static ValueTask ResetFailedStreamAsync(HttpTransferException failure, IHttpStreamConnection? requestStream, ConnectResult connect, IConnection connection, TimeProvider timeProvider) =>
        WithinStreamCleanupLimitAsync(TrailerStreamOf(requestStream, connection), timeProvider, cleanup => EndFailedStreamAsync(failure, requestStream, connect, connection, cleanup));

    /// <summary>
    /// When the failure ends only the stream (<see cref="FailsOnlyItsStream" />, or the server
    /// reset an HTTP/3 one, BL-5997), ends the stream unless it has ended both ways
    /// (<see cref="EndGivenUpStreamAsync" />), an HTTP/3 one after reading what has arrived of
    /// its response (<see cref="Http3StreamConnection.ReadArrivedResponseAsync" />); and after
    /// any failure, resets an HTTP/2 one whose response ended it with the upload unsent
    /// (<see cref="ResetFailedStreamUploadAsync" />), even on a connection that takes no new
    /// stream.
    /// </summary>
    private static async ValueTask EndFailedStreamAsync(HttpTransferException failure, IHttpStreamConnection? requestStream, ConnectResult connect, IConnection connection, CancellationToken cancellationToken)
    {
        IHttpStreamConnection? stream = TrailerStreamOf(requestStream, connection);
        if (FailsOnlyItsStream(failure.ExitCode, stream is Http3StreamConnection) || ResetsHttp3Stream(failure, stream))
        {
            await ((stream as Http3StreamConnection)?.ReadArrivedResponseAsync() ?? ValueTask.CompletedTask).ConfigureAwait(false);
            await EndGivenUpStreamAsync(stream, connect, cancellationToken).ConfigureAwait(false);
        }

        await ResetFailedStreamUploadAsync(requestStream, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Tells whether <paramref name="failure" /> is the server's reset of the HTTP/3 stream
    /// <paramref name="stream" />: curl marks the transfer done and keeps the connection
    /// (measured, BL-5997).
    /// </summary>
    private static bool ResetsHttp3Stream(HttpTransferException failure, IHttpStreamConnection? stream) =>
        failure.LeavesConnectionIntact && stream is Http3StreamConnection;

    /// <summary>
    /// Tells whether a failure with <paramref name="exitCode" /> ends only its stream, so the
    /// connection carries the next transfer: <c>-f</c>'s on HTTP/2 or HTTP/3, and over HTTP/3
    /// also <c>--max-filesize</c>'s and a failed write's (measured, BL-5977, BL-5983,
    /// BL-5996, ADR-1415).
    /// </summary>
    private static bool FailsOnlyItsStream(CurlExitCode exitCode, bool isHttp3) =>
        exitCode == CurlExitCode.HttpReturnedError
            || (isHttp3 && exitCode is CurlExitCode.FilesizeExceeded or CurlExitCode.WriteError);

    /// <summary>
    /// Sends <paramref name="plan" />, framed for HTTP/2 or HTTP/3 when <paramref name="streams" /> is set,
    /// then each retry the response asks for while the connection stays open and its peer has not
    /// closed it (<see cref="IConnection.HasPeerClosed" />). After an h2c
    /// upgrade the retries go out on new streams of the session the connection switched to, as
    /// curl sends them (measured, BL-866 Notes), and that session is given back with the outcome.
    /// </summary>
    private async ValueTask<(HttpAttemptOutcome Outcome, Http2Session? UpgradedSession)> ExchangeWithRetriesAsync(
        HttpRequestPlan plan,
        ConnectResult connect,
        IConnection connection,
        TransferReport? earlier,
        IHttpStreamSession? streams)
    {
        HttpRequestPlan unprobed = OnNtlmAuthenticatedConnection(plan, connect, earlier);
        HttpRequestPlan first = streams is null ? unprobed : unprobed.ForHttp2OrHttp3();
        HttpAttemptOutcome outcome = await ExchangeAsync(first, connect, connection, earlier, newConnection: !connect.IsReused, streams).ConfigureAwait(false);
        Http2Session? upgradedSession = outcome.UpgradedSession;
        streams ??= upgradedSession;
        while (RetryOnSameConnection(outcome, connection) is { } retry)
        {
            ReportRetryOnSameConnection(retry, connect);
            if (retry.UploadRewindFailure is { } rewindFailure)
            {
                return (new HttpAttemptOutcome(UploadRewindFailed(retry, rewindFailure, outcome.Result.Report), null, outcome.KeepsAlive), upgradedSession);
            }

            retry.Progress.ReportRequestRetried();
            HttpRequestPlan next = streams is null ? retry : retry.ForHttp2OrHttp3();
            outcome = await ExchangeAsync(next, connect, connection, outcome.Result.Report, newConnection: false, streams).ConfigureAwait(false);
        }

        return (outcome, upgradedSession);
    }

    /// <summary>
    /// Gives the retry <paramref name="outcome" /> asks for when it can go out on the same
    /// connection: the connection persists and its peer has not closed it. curl 8.21.0 asks a
    /// kept connection whether it is alive before it sends on it again; one the server has
    /// closed is left intact and the retry issued anew, so the pool reports it dead and opens a
    /// fresh one (BL-2018, ADR-0467). A retry whose
    /// <see cref="HttpVersionPreference.Http2PriorKnowledge" /> is ignored for a forwarding proxy
    /// (<see cref="IgnoresPriorKnowledge" />) never does: curl wants HTTP/2 alone, so it does not
    /// reuse the HTTP/1.x connection (measured, BL-6155 Notes). Gives <see langword="null" />
    /// otherwise.
    /// </summary>
    private static HttpRequestPlan? RetryOnSameConnection(HttpAttemptOutcome outcome, IConnection connection) =>
        outcome.KeepsAlive && !connection.HasPeerClosed && outcome.Retry is { } retry && !IgnoresPriorKnowledge(retry) ? retry : null;

    /// <summary>
    /// Reports what curl 8.21.0 writes between a response it answers with another request and
    /// that request, sent on the same connection (measured, BL-959 Notes): the connection left
    /// intact, <c>Issue another request to this URL: '...'</c>, then the connection reused, which
    /// the console writes as <c>Reusing existing http: connection with host ...</c>.
    /// </summary>
    private static void ReportRetryOnSameConnection(HttpRequestPlan retry, ConnectResult connect)
    {
        ConnectTarget target = TargetOf(retry);
        ITransferEvents events = retry.Context.Events;
        events.ReportInfo(LeftIntactLine(target, connect));
        events.ReportInfo(HttpConnectionInfoLines.IssueAnotherRequest(retry.Context.Url, retry.Options.CommandLineTextEncoding));
        events.ReportConnectionReused(new ConnectionReusedEvent
        {
            Scheme = target.PoolScheme!,
            IsProxy = target.IsForwardProxy || target.Proxy is not null,
            HostName = target.Proxy?.Host ?? target.Host,
            Port = target.Proxy?.Port ?? target.Port,
            ConnectionNumber = connect.ConnectionNumber,
        });
    }

    /// <summary>
    /// Decides whether the connection speaks HTTP/2 (ADR-0141): when the TLS handshake agreed
    /// <c>h2</c> with ALPN, and else, from the first byte, with
    /// <see cref="HttpVersionPreference.Http2PriorKnowledge" /> unless the request goes to a
    /// forwarding proxy (<see cref="IgnoresPriorKnowledge" />).
    /// </summary>
    private static bool SpeaksHttp2(HttpRequestPlan plan, ConnectResult connect) =>
        connect.ApplicationProtocol == "h2"
            || (plan.Options.Version == HttpVersionPreference.Http2PriorKnowledge && !IgnoresPriorKnowledge(plan));

    /// <summary>
    /// Tells whether <see cref="HttpVersionPreference.Http2PriorKnowledge" /> is ignored
    /// because the request goes to a forwarding proxy, HTTP or HTTPS, which curl speaks HTTP/1.x
    /// to; through a tunnel it is honoured (measured, BL-6152 Notes).
    /// </summary>
    private static bool IgnoresPriorKnowledge(HttpRequestPlan plan) =>
        plan.Options.Version == HttpVersionPreference.Http2PriorKnowledge && plan.ForwardProxy is not null;

    /// <summary>
    /// Gives the session that carries each request on a stream of its own over the connection:
    /// the HTTP/3 session a QUIC connect made, which a pooled connection holds (BL-735), the HTTP/2 session an earlier transfer left with
    /// a pooled connection (BL-817), a new HTTP/2 session for a connection that speaks HTTP/2
    /// (<see cref="SpeaksHttp2" />), or <see langword="null" /> for HTTP/1.x.
    /// </summary>
    private IHttpStreamSession? StreamSessionOf(HttpRequestPlan plan, ConnectResult connect, IConnection connection) =>
        (IHttpStreamSession?)(connection as Http3Session)
            ?? (connection.Session as IHttpStreamSession)
            ?? (SpeaksHttp2(plan, connect) ? new Http2Session(connection, isPushEnabled: Http2PushSink is not null, plan.Context.TimeProvider) : null);
}
