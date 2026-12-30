using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

internal sealed partial class ConnectionEndPointRecorder
{
    /// <summary>
    /// What the transfer running in the current asynchronous flow has recorded. <see cref="Clear" /> gives each transfer
    /// its own, so under <c>-Z</c> the transfers that share this recorder report their own connections, end points, times,
    /// errors and status codes, not each other's (BL-6227, BL-7615, BL-7620).
    /// </summary>
    private readonly AsyncLocal<TransferRecording> recordings = new() { Value = new TransferRecording() };

    private TransferRecording Current => recordings.Value!;

    /// <summary>Everything recorded for one transfer.</summary>
    private sealed class TransferRecording
    {
        /// <summary>How many connections the transfer opened or lost, and whether it used a proxy.</summary>
        internal readonly ConnectionCounts Counts = new();

        /// <summary>The clock of the transfer.</summary>
        internal TimeProvider TransferClock = TimeProvider.System;

        /// <summary>Whether the transfer's first connection has been recorded.</summary>
        internal bool ConnectionRecorded;

        /// <summary>The local end of the first connection, or <see langword="null" /> when unknown.</summary>
        internal IPEndPoint? LocalEndPoint;

        /// <summary>The remote end of the first connection, or <see langword="null" /> when it is not an IP end point.</summary>
        internal IPEndPoint? RemoteEndPoint;

        /// <summary>
        /// The <c>%{remote_ip}</c> text of the first connection when it went through a Unix domain
        /// socket, or <see langword="null" />.
        /// </summary>
        internal string? UnixSocketRemoteIp;

        /// <summary>The connect timings of the first connection, or <see langword="null" /> when none was given.</summary>
        internal ConnectTimings? FirstConnectTimings;

        /// <summary>The local end of the first datagram channel, or <see langword="null" />.</summary>
        internal IPEndPoint? DatagramLocalEndPoint;

        /// <summary>The timestamp at which the first datagram channel opened, or <see langword="null" /> when none was opened.</summary>
        internal long? DatagramOpenedAt;

        /// <summary>The local end point of the first connect that failed with its TCP connection open (EXT-097).</summary>
        internal IPEndPoint? FailedLocalEndPoint;

        /// <summary>The peer of the first connect that failed with its TCP connection open (EXT-097).</summary>
        internal IPEndPoint? FailedRemoteEndPoint;

        /// <summary>The connect timings of the first connect whose TLS handshake failed, or <see langword="null" />.</summary>
        internal ConnectTimings? FailedHandshakeTimings;

        /// <summary>The operating system's error number of the last failed connect attempt, or <c>0</c>.</summary>
        internal long OsErrno;

        /// <summary>Why the last failed SOCKS proxy handshake failed, or <see cref="CurlProxyCode.Ok" />.</summary>
        internal CurlProxyCode ProxyError;

        /// <summary>The local end of the redirect hop before this one, or <see langword="null" />.</summary>
        internal IPEndPoint? EarlierLocalEndPoint;

        /// <summary>The remote end of the redirect hop before this one, or <see langword="null" />.</summary>
        internal IPEndPoint? EarlierRemoteEndPoint;

        /// <summary>The status code the redirect hop before this one received, or <c>0</c>.</summary>
        internal int EarlierResponseCode;

        /// <summary>The status code the transfer's report carried, or <c>0</c>.</summary>
        internal int ResponseCode;

        /// <summary>The status of the proxy's reply to the transfer's last CONNECT, or <c>0</c>.</summary>
        internal int ConnectResponseCode;

        /// <summary>The status of the proxy's reply to the CONNECT of the redirect hop before this one, or <c>0</c>.</summary>
        internal int EarlierConnectResponseCode;

        /// <summary>Until when the transfer counts a CONNECT reply's header lines in <c>%{num_headers}</c>.</summary>
        internal ConnectReplyHeaderCounting HeaderCounting;

        /// <summary>The events that note each line the transfer's server sends, or <see langword="null" />.</summary>
        internal ConnectReplyCountingTransferEvents? CountingEvents;

        /// <summary>Whether the transfer's last connect that got a CONNECT reply opened its tunnel.</summary>
        internal bool LastTunnelOpened;

        /// <summary>The bytes of the proxy's replies to every CONNECT of the transfer.</summary>
        internal long ConnectHeaderBytes;

        /// <summary>How many header lines the proxy's reply to the transfer's last CONNECT held, a refused first line included.</summary>
        internal int ConnectHeaderCount;

        /// <summary>The header lines of the CONNECT replies that have not ended since the last one that did.</summary>
        internal int UnendedHeaderCount;

        /// <summary>The bytes curl wrote of CONNECT replies it refused at their first line, which gave no status (BL-7581).</summary>
        internal long RefusedReplyBytes;

        /// <summary>How many connects of the transfer the proxy replied to with a CONNECT reply of their own.</summary>
        internal int ConnectReplyCount;

        /// <summary>A redirect's next hop: nothing recorded yet, but what it may report of this hop and those before it.</summary>
        internal TransferRecording ForNextHop() => new()
        {
            EarlierLocalEndPoint = LocalEndPoint ?? EarlierLocalEndPoint,
            EarlierRemoteEndPoint = RemoteEndPoint ?? EarlierRemoteEndPoint,
            EarlierResponseCode = Math.Max(ResponseCode, EarlierResponseCode),
            EarlierConnectResponseCode = ConnectResponseCode,
        };
    }
}
