using Curl.Protocol.Abstractions;

namespace Curl.Engine;

internal sealed partial class ConnectionEndPointRecorder
{
    /// <summary>
    /// Gets the connect timings of the transfer's first connect that failed with exit 35, 60 or 90 after its TCP
    /// connection opened, the source of <c>%{time_namelookup}</c> and <c>%{time_connect}</c> for a transfer that
    /// opened nothing, or <see langword="null" /> when no connect failed so.
    /// </summary>
    internal ConnectTimings? FailedHandshakeTimings => Current.FailedHandshakeTimings;

    /// <summary>
    /// Records a connect whose TLS handshake failed: exit 35, 60 or 90 with timings that say the TCP connection had
    /// opened. curl 8.22.0 counts it in <c>%{num_connects}</c> and reports its <c>%{time_connect}</c>, with
    /// <c>%{time_appconnect}</c> 0 and no end points (measured, BL-6100). Any other result records nothing.
    /// </summary>
    /// <param name="connect">The connect's result.</param>
    /// <returns><see langword="true" /> when the connect was a failed handshake and was counted, with its end points.</returns>
    internal bool RecordFailedHandshake(ConnectResult connect)
    {
        if (!IsFailedHandshake(connect))
        {
            return false;
        }

        Current.FailedHandshakeTimings ??= connect.Timings;
        RecordFailedAfterOpening(connect.LocalEndPointBeforeFailure, connect.RemoteEndPointBeforeFailure);
        return true;
    }

    // Exit 35, 60 or 90 (a pinned public key that did not match, EXT-226) with a connect time, or the connect limit ending the handshake over an open connection (GF-0113, test5029).
    private static bool IsFailedHandshake(ConnectResult connect) =>
        connect.Timings?.Connected is not null && (IsTlsFailure(connect.ExitCode) || IsTimedOutAfterConnecting(connect));

    private static bool IsTlsFailure(CurlExitCode exitCode) =>
        exitCode is CurlExitCode.SslConnectError or CurlExitCode.PeerFailedVerification or CurlExitCode.SslPinnedPubKeyNotMatch;

    private static bool IsTimedOutAfterConnecting(ConnectResult connect) =>
        connect.ExitCode == CurlExitCode.OperationTimedOut && connect.IsTcpConnectedBeforeFailure;
}
