using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>
/// Maps what ends a QUIC connection to curl's exit code (ADR-0144 section 7, ADR-0165,
/// ADR-0177): the server's CONNECTION_CLOSE, a TLS failure the client detected, and, once
/// the handshake is complete, a transport error, a stateless reset and the idle timeout.
/// </summary>
internal static class QuicHandshakeFailures
{
    /// <summary>curl's message for exit 56, which it prints when <c>ngtcp2_conn_read_pkt</c> fails after the handshake without a message of its own.</summary>
    public const string ReceiveFailureMessage = "Failure when receiving data from the peer";

    /// <summary>curl's message for exit 56 when the server closed the connection after response bytes had been delivered: its egress then fails with <c>ERR_DRAINING</c> (curl 8.23.0, <c>cf-ngtcp2-cmn.c</c>).</summary>
    public const string DrainingMessage = "ngtcp2_conn_writev_stream returned error: ERR_DRAINING";

    private const ulong CryptoErrorLast = 0x01ff;

    /// <summary>The failure of a connection whose idle timeout passed: <c>ngtcp2_conn_handle_expiry</c> returns <c>ERR_IDLE_CLOSE</c>, which curl reports as exit 55.</summary>
    public static QuicHandshakeFailure IdleTimeout { get; } = new(CurlExitCode.SendError, "ngtcp2_conn_handle_expiry returned error: ERR_IDLE_CLOSE");

    /// <summary>The failure of a connection lost after the handshake, to a transport error, a stateless reset or the server's CONNECTION_CLOSE: exit 56 with curl's message for it.</summary>
    public static QuicHandshakeFailure ConnectionLost { get; } = new(CurlExitCode.RecvError, ReceiveFailureMessage);

    /// <summary>The failure for transport parameters the client refuses, or a server that sent none: exit 56 with no reason, as ngtcp2 gives curl 8.24.0 none (ADR-1895).</summary>
    public static QuicHandshakeFailure TransportParametersRefused { get; } = new(CurlExitCode.RecvError, string.Empty) { EndsWithFailedToConnect = true };

    /// <summary>The failure for handshake messages longer than curl takes: exit 56 with no reason, as curl 8.24.0 gives none (BL-7347).</summary>
    public static QuicHandshakeFailure HandshakeTooLong { get; } = new(CurlExitCode.RecvError, string.Empty) { EndsWithFailedToConnect = true };

    /// <summary>Returns the transport error that carries a TLS alert, <c>CRYPTO_ERROR</c> 0x0100 plus the alert (RFC 9001 section 4.8).</summary>
    public static QuicTransportErrorCode CryptoError(TlsAlertDescription alert) => QuicTransportErrorCode.CryptoErrorBase + (byte)alert;

    /// <summary>
    /// Maps the server closing the connection. During the handshake <c>CONNECTION_REFUSED</c>
    /// is exit 8 and any other transport or application error, a TLS alert included, exit 7;
    /// once the handshake is complete every close is exit 56.
    /// </summary>
    public static QuicHandshakeFailure FromServerClose(QuicConnectionCloseFrame close, bool handshakeComplete)
    {
        if (handshakeComplete)
        {
            return ConnectionLost with { ServerClose = close };
        }

        var exitCode = close.FrameType is not null && close.ErrorCode == (ulong)QuicTransportErrorCode.ConnectionRefused
            ? CurlExitCode.WeirdServerReply
            : CurlExitCode.CouldntConnect;
        return new QuicHandshakeFailure(exitCode, $"The server closed the QUIC connection with {Describe(close)}.") { ServerClose = close, EndsWithFailedToConnect = true };
    }

    /// <summary>
    /// Maps a transport error the client detected in what the server sent: during the handshake <see cref="TransportParametersRefused" />
    /// for its transport parameters, the version in them included, and exit 7 with the reason for anything else; exit 56 once it is complete.
    /// </summary>
    public static QuicHandshakeFailure FromTransportError(QuicTransportException error, bool handshakeComplete) => handshakeComplete
        ? ConnectionLost
        : error.ErrorCode is QuicTransportErrorCode.TransportParameterError or QuicTransportErrorCode.VersionNegotiationError
        ? TransportParametersRefused
        : new QuicHandshakeFailure(CurlExitCode.CouldntConnect, error.Message);

    /// <summary>
    /// Maps a TLS failure the client detected: the verifier rejecting the certificate is the exit code and message it gave as an
    /// (exit code, message) pair (90 for a <c>--pinnedpubkey</c> mismatch, EXT-212), else exit 60 with its reason. Any other failure
    /// is exit 60 with no reason, whatever the server's certificate: curl 8.24.0 asks its TLS library for none over QUIC (ADR-1895).
    /// </summary>
    public static QuicHandshakeFailure FromTls(TlsHandshakeFailure failure) => failure.CertificateRejection is ValueTuple<CurlExitCode, string> rejected
        ? new QuicHandshakeFailure(rejected.Item1, rejected.Item2, failure)
        : failure.IsCertificateRejection
        ? new QuicHandshakeFailure(CurlExitCode.PeerFailedVerification, $"{failure.CertificateRejection}", failure)
        : new QuicHandshakeFailure(CurlExitCode.PeerFailedVerification, string.Empty, failure) { EndsWithFailedToConnect = true };

    private static string Describe(QuicConnectionCloseFrame close)
    {
        var reason = close.ReasonPhrase.IsEmpty ? string.Empty : $" ({System.Text.Encoding.UTF8.GetString(close.ReasonPhrase.Span)})";
        if (close.FrameType is null)
        {
            return $"application error 0x{close.ErrorCode:x}{reason}";
        }

        return close.ErrorCode is >= (ulong)QuicTransportErrorCode.CryptoErrorBase and <= CryptoErrorLast
            ? $"TLS alert {(TlsAlertDescription)(close.ErrorCode - (ulong)QuicTransportErrorCode.CryptoErrorBase)}{reason}"
            : $"transport error {(QuicTransportErrorCode)close.ErrorCode}{reason}";
    }
}
