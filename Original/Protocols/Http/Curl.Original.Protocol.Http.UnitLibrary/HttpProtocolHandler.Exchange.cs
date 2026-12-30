using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that defines HttpExchange, the parts of one exchange.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// What one exchange has learned so far, turned into a <see cref="TransferReport" /> when
    /// the transfer ends, successfully or not.
    /// </summary>
    /// <param name="connect">The connect that opened the connection.</param>
    /// <param name="connection">The connection the exchange runs on.</param>
    /// <param name="method">The request's method.</param>
    /// <param name="headSize">The request head's size in bytes.</param>
    /// <param name="upload">The writer that sends the request body.</param>
    /// <param name="earlier">
    /// The report of the exchange a retry answers, whose request and header sizes and
    /// connections this one's report adds to, as curl 8.21.0's <c>%{size_request}</c>,
    /// <c>%{size_header}</c> and <c>%{num_connects}</c> do (BL-181 and BL-260 Notes);
    /// <see langword="null" /> for the first exchange.
    /// </param>
    /// <param name="newConnection">
    /// <see langword="true" /> when this exchange opened its connection, rather than reusing
    /// the one <paramref name="earlier" /> used.
    /// </param>
    private sealed class HttpExchange(
        ConnectResult connect,
        IConnection connection,
        string method,
        int headSize,
        HttpRequestBodyWriter upload,
        TransferReport? earlier,
        bool newConnection)
    {
        /// <summary>
        /// Gets or sets the final response head, <see langword="null" /> until it is read.
        /// </summary>
        internal HttpResponseHead? Head { get; set; }

        /// <summary>
        /// Gets a value indicating whether the transfer goes through a proxy, forwarded or
        /// tunnelled, the report's <see cref="TransferReport.UsedProxy" />.
        /// </summary>
        internal bool UsedProxy { get; init; }

        /// <summary>
        /// Gets or sets the final head's <c>Location</c> resolved against the request URL,
        /// <see langword="null" /> until the head is read or when it names none.
        /// </summary>
        internal string? RedirectUrl { get; set; }

        /// <summary>
        /// Gets the moment the transfer began, the report's <see cref="TransferTimings.Started" />.
        /// </summary>
        internal required long Started { get; init; }

        /// <summary>
        /// Gets the clock every timestamp of the exchange is taken on.
        /// </summary>
        internal required TimeProvider TimeProvider { get; init; }

        /// <summary>
        /// Gets the connection the response is read through, which records when its first
        /// byte arrived.
        /// </summary>
        internal required HttpFirstByteTimingConnection ResponseConnection { get; init; }

        /// <summary>
        /// Gets how many resends after a 417 this transfer made before this exchange, the
        /// report's <see cref="TransferReport.RedirectCount" /> (BL-396 Notes).
        /// </summary>
        internal int RedirectCount { get; init; }

        /// <summary>
        /// Gets the scheme a server picked for the exchange's request, the report's
        /// <see cref="TransferReport.AuthSchemePicked" /> (BL-1819).
        /// </summary>
        internal HttpAuthSchemes AuthSchemePicked { get; init; }

        /// <summary>
        /// Gets the scheme the exchange's request answered a proxy's challenge with, or an earlier hop picked, the
        /// report's <see cref="TransferReport.ProxyAuthSchemePicked" /> (BL-2367).
        /// </summary>
        internal HttpAuthSchemes ProxyAuthSchemePicked { get; init; }

        /// <summary>
        /// Gets or sets every scheme a 401 offered during the transfer up to this exchange's
        /// response, the report's <see cref="TransferReport.AuthSchemesOffered" /> (BL-3256).
        /// </summary>
        internal HttpAuthSchemes AuthSchemesOffered { get; set; }

        /// <summary>
        /// Gets or sets every scheme a 407 offered during the transfer up to this exchange's
        /// response, the report's <see cref="TransferReport.ProxyAuthSchemesOffered" /> (BL-3256).
        /// </summary>
        internal HttpAuthSchemes ProxyAuthSchemesOffered { get; set; }

        /// <summary>
        /// Gets the Digest value the exchange's request was sent with, the report's
        /// <see cref="TransferReport.DigestAuthorizationSent" /> (BL-2252).
        /// </summary>
        internal string? DigestAuthorizationSent { get; init; }

        /// <summary>
        /// Gets the Digest value the exchange's request was sent to the proxy with, the report's
        /// <see cref="TransferReport.ProxyDigestAuthorizationSent" /> (STD-458).
        /// </summary>
        internal string? ProxyDigestAuthorizationSent { get; init; }

        /// <summary>
        /// Gets a value indicating whether the transfer held a Digest nonce before the exchange's
        /// response (<see cref="HttpRequestPlan.HoldsDigestNonce" />), from which the report's
        /// <see cref="TransferReport.DigestStaysAvailable" /> is decided (BL-2820).
        /// </summary>
        internal bool HeldDigestNonce { get; init; }

        /// <summary>Gets a value indicating whether the authenticator keeps a refused Digest answer's nonce (<see cref="IHttpAuthenticator.KeepsNonceOfRefusedDigestAnswer" />, BL-7596).</summary>
        internal bool KeepsRefusedDigestNonce { get; init; }

        /// <summary>Gets a value indicating whether the transfer held a forward proxy's Digest nonce before the exchange's response (<see cref="HttpRequestPlan.HoldsProxyDigestNonce" />, BL-7542).</summary>
        internal bool HeldProxyDigestNonce { get; init; }

        /// <summary>Gets the forward proxy the exchange's request went to, or <see langword="null" />.</summary>
        internal ProxyEndpoint? ForwardProxy { get; init; }

        /// <summary>
        /// Gets a value indicating whether the exchange's request was sent with an NTLM
        /// <c>Authorization</c> value, whose handshake a bare <c>NTLM</c> challenge in the response
        /// refuses (<see cref="TransferReport.DigestStaysAvailable" />, BL-2823).
        /// </summary>
        internal bool SentNtlmAuthorization { get; init; }

        /// <summary>
        /// Gets or sets the moment the first request byte was about to be sent,
        /// <see langword="null" /> until then.
        /// </summary>
        internal long? RequestReady { get; set; }

        /// <summary>
        /// Gets or sets the moment the last request byte was sent, <see langword="null" />
        /// until then.
        /// </summary>
        internal long? RequestSent { get; set; }

        private const long UploadBufferedByCurl = 131072;

        /// <summary>
        /// Builds the report of a transfer <c>-m</c> ended, counting what arrived and what an HTTP/2 or HTTP/3 stream
        /// still held when it did (STD-571). curl has then taken no more than its 128 KiB of upload buffers,
        /// the request head included (8.24.0 reports 131072 for <c>%{size_request}</c>).
        /// </summary>
        internal TransferReport ReportOfTimeout(HttpResponseBodyReader body)
        {
            TransferReport report = Report(body);
            long held = Math.Max(0, Math.Min(upload.BytesHeldByStream, UploadBufferedByCurl - HeadSizeSent()));
            return report with
            {
                DownloadSize = body.BytesArrived,
                UploadSize = report.UploadSize + held,
                RequestSize = report.RequestSize + held,
            };
        }

        /// <summary>
        /// Builds the report: what the connect and request told, their timings with the
        /// transfer's end taken now, and what the final head told once it was read. The request
        /// size counts the body bytes sent, chunk framing included, as well as the head once the request was ready to send (a request refused before it, as an HTTP/1.0 upload of unknown size is, counts none: CGR-263), as curl 8.21.0's
        /// <c>%{size_request}</c> does (BL-175 Notes); the upload size counts the chunk framing too, as
        /// libcurl 8.22.0's <c>CURLINFO_SIZE_UPLOAD_T</c> does (BL-3320).
        /// </summary>
        /// <param name="body">
        /// The body reader, whose bytes accepted before and after content decoding are
        /// <c>%{size_download}</c> and <c>%{size_delivered}</c> (BL-516).
        /// </param>
        /// <returns>The report.</returns>
        internal TransferReport Report(HttpResponseBodyReader body)
        {
            TransferReport report = StatusSoFar() with
            {
                Method = method,
                RequestSize = RequestSizeSoFar() + HeadSizeSent() + upload.BytesSent,
                UploadSize = upload.BytesSent,
                DownloadSize = body.BytesWritten,
                DeliveredSize = body.BytesDelivered,
                HeaderSize = HeaderSizeSoFar(),
                ConnectionCount = ConnectionCountSoFar() + (newConnection ? 1 + connect.ReconnectCount : 0),
                OsErrno = earlier?.OsErrno ?? 0,
                RedirectCount = RedirectCount,
                ResponseHeadersStored = body.HeadersStored,
                AuthSchemePicked = AuthSchemePicked,
                ProxyAuthSchemePicked = ProxyAuthSchemePicked,
                AuthSchemesOffered = AuthSchemesOffered,
                ProxyAuthSchemesOffered = ProxyAuthSchemesOffered,
                DigestAuthorizationSent = DigestAuthorizationSent,
                ProxyDigestAuthorizationSent = ProxyDigestAuthorizationSent,
                HoldsDigestNonce = HoldsNonceOnceOffered(HeldDigestNonce, AuthSchemesOffered),
                HoldsProxyDigestNonce = HoldsNonceOnceOffered(HeldProxyDigestNonce, ProxyAuthSchemesOffered),
                ProxyConnectResponseCode = connect.ProxyConnectResponseCode,
                UsedProxy = UsedProxy,
                LocalEndPoint = connect.LocalEndPoint ?? connection.LocalEndPoint as IPEndPoint,
                PeerCertificates = PeerCertificatesSoFar(),
                RemoteEndPoint = connection.RemoteEndPoint as IPEndPoint,
                Timings = TimingsNow(),
            };
            return Head is null ? report : WithAuthenticationLeftBy(Head, WithHead(report, Head, body.StreamTrailers) with { TrailerCount = body.StreamTrailers.Count + body.ChunkedTrailerCount, HeaderSize = report.HeaderSize + Head.HeadBytes.Length + body.TrailerBytes.Length + body.StreamTrailerByteCount, RedirectUrl = RedirectUrl });
        }

        // What the response head leaves of Digest for the handle's next transfer.
        private TransferReport WithAuthenticationLeftBy(HttpResponseHead head, TransferReport report)
        {
            bool staysAvailable = DigestStaysAvailableAfter(HeldDigestNonce, SentNtlmAuthorization, head);
            return WithProxyDigestLeftBy(head, report with { DigestStaysAvailable = staysAvailable, KeepsSentDigestAnswer = staysAvailable && KeepsRefusedDigestNonce });
        }

        // What a 407 to a Digest answer leaves of the proxy's login for the handle's next transfer. curl's SSPI build keeps the
        // answer's nonce and counts on; its OpenSSL build, and either after stale=true, takes the 407's nonce, which the next
        // transfer answers from 1 (measured, BL-7609).
        private TransferReport WithProxyDigestLeftBy(HttpResponseHead head, TransferReport report)
        {
            string[] challenges = ValuesOf(head, "Proxy-Authenticate");
            if (head.StatusLine.StatusCode != 407 || !OffersDigest(challenges))
            {
                return report;
            }

            report = report with { ProxyDigestStaysAvailable = SetsAuthProblem(HeldProxyDigestNonce, sentNtlmAuthorization: false, challenges) };
            return ProxyDigestAuthorizationSent is not null && ForwardProxy is { } proxy && TakesRefusingNonce(challenges)
                ? report with { ProxyDigestAuthorizationSent = null, ProxyChallengesLeftUnanswered = new UnansweredProxyChallenges(proxy.Host, proxy.Port, challenges) }
                : report;
        }

        private bool TakesRefusingNonce(string[] challenges) => !KeepsRefusedDigestNonce || HttpDigestStaleChallenge.IsOfferedIn(challenges);

        /// <summary>
        /// Counts the CONNECT reply's header lines in <c>%{num_headers}</c> when the exchange that opened the tunnel
        /// failed or timed out before a whole status line arrived in <paramref name="headBytes" />, as curl 8.24.0 does:
        /// its header API then still holds the CONNECT reply as the last response (measured, BL-7519, BL-7587).
        /// </summary>
        internal TransferReport WithTunnelHeadersCounted(TransferReport report, ReadOnlySpan<byte> headBytes) =>
            Head is null && newConnection && !connect.IsReused && !headBytes.Contains((byte)'\n')
                ? report with { ConnectReplyHeaderCount = connect.ConnectReplyHeadersStored }
                : report;

        // The earlier exchanges' header bytes, and this connection's CONNECT replies where it is new, so a retry that
        // needed a second tunnel counts both, as curl 8.24.0 does (BL-7639).
        private long HeaderSizeSoFar() =>
            earlier is null
                ? connect.ProxyConnectHeaderBytes
                : earlier.HeaderSize + (newConnection ? connect.ProxyConnectHeaderBytes : 0);

        // curl lists the certificates at a handshake, so a reused connection adds none: the transfer keeps
        // what an earlier attempt's handshake listed, or has none (STD-529, ADR-1713).
        private IReadOnlyList<ReadOnlyMemory<byte>> PeerCertificatesSoFar() =>
            connect.IsReused ? earlier?.PeerCertificates ?? [] : connect.PeerCertificates;

        // An attempt that gets no response leaves the status, version and content type of the challenge it answers, as curl 8.24.0's
        // %{http_code}, %{http_version} and %{content_type} show (measured, BL-7518 Notes).
        private TransferReport StatusSoFar() =>
            earlier is null ? new() : new() { ResponseCode = earlier.ResponseCode, HttpVersion = earlier.HttpVersion, ContentType = earlier.ContentType, FollowedHeaderCount = earlier.HeaderCount };

        private long RequestSizeSoFar() => earlier?.RequestSize ?? 0;

        private int HeadSizeSent() => RequestReady is null ? 0 : headSize;

        private int ConnectionCountSoFar() => earlier?.ConnectionCount ?? 0;

        private TransferTimings TimingsNow() =>
            new(
                Started,
                connect.Timings,
                RequestReady,
                RequestSent,
                ResponseConnection.FirstByteReceived,
                TimeProvider.GetTimestamp());

        private static TransferReport WithHead(TransferReport report, HttpResponseHead head, IReadOnlyList<KeyValuePair<string, string>> streamTrailers) =>
            report with
            {
                ResponseCode = head.StatusLine.StatusCode,
                HttpVersion = head.StatusLine.Version,
                // HTTP/2 and HTTP/3 trailers stay out of the headers, so %header{} and %{header_json} leave them out as curl does (BL-5392); their count is TrailerCount.
                ResponseHeaders = [.. head.Headers.Select(header => KeyValuePair.Create(header.Name, header.Value))],
                UnwrittenHeaderCount = head.HasUnwrittenHeader ? 1 : 0,
                FollowedHeaderCount = 0,
                TrailerCount = streamTrailers.Count,
                ContentType = head.Headers.LastOrDefault(IsContentType)?.Value,
                HeaderSize = report.HeaderSize + head.HeadBytes.Length,
            };

        private static bool IsContentType(HttpResponseHeader header) =>
            string.Equals(header.Name, "Content-Type", StringComparison.OrdinalIgnoreCase);
    }
}
