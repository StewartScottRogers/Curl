using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Gives a failed connect curl's number for the connection it tried, as curl 8.21.0 numbers
/// every connection it creates, a failed one included: an unresolvable host closes
/// <c>#0</c> and a refused connect after it closes <c>#1</c> (measured, ADR-0109).
/// </summary>
internal static class NumberedConnectFailure
{
    /// <summary>
    /// Returns <paramref name="failure" /> with <paramref name="connectionNumber" /> as its
    /// <see cref="ConnectResult.ConnectionNumber" />, keeping its exit code, message, timings,
    /// last socket error, SOCKS proxy error, peer certificates, whether it was refused, whether its TCP connection was open (STD-231), the
    /// CONNECT reply it carries (BL-7644), the
    /// <c>Proxy-Authorization</c> its CONNECT carried (BL-7557) the challenges that refused it (BL-7609) and its redials (BL-7706).
    /// </summary>
    public static ConnectResult Of(ConnectResult failure, long connectionNumber) =>
        failure.IsConnectionRefused
            ? ConnectResult.Refused(failure.ErrorMessage!, failure.Timings, connectionNumber).WithConnectReply(failure.ProxyConnectResponseCode, failure.ConnectReplyHeadersStored, failure.ProxyConnectHeaderBytes).WithTcpConnectedBeforeFailure(failure.IsTcpConnectedBeforeFailure).WithProxyRefusingChallenges(failure.ProxyRefusingChallenges).WithReconnectCount(failure.ReconnectCount)
            : ConnectResult.Failed(failure.ExitCode, failure.ErrorMessage!, failure.Timings, connectionNumber, failure.ProxyConnectResponseCode, failure.LastSocketError, failure.ProxyError, failure.ConnectReplyHeadersStored, failure.ProxyConnectHeaderBytes).WithTcpConnectedBeforeFailure(failure.IsTcpConnectedBeforeFailure).WithEndPointsBeforeFailure(failure.LocalEndPointBeforeFailure, failure.RemoteEndPointBeforeFailure).WithPeerCertificates(failure.PeerCertificates).WithProxyAuthorizationSent(failure.ProxyAuthorizationSent).WithProxyRefusingChallenges(failure.ProxyRefusingChallenges).WithReconnectCount(failure.ReconnectCount);
}
