using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// What <see cref="HttpProxyTunnel.ReadReplyAsync(Protocol.Abstractions.IConnection, CancellationToken)" /> read from the proxy: the status code
/// and the header fields curl acts on of a complete reply, or the exit code and message for one
/// curl gives up on.
/// </summary>
/// <param name="StatusCode">
/// The status code on the reply's first line, <c>0</c> when that line did not end or is not an HTTP status line.
/// </param>
/// <param name="FailureMessage">
/// The message curl prints when it gives up on the reply - cut short or too large, exit 56, or
/// a <c>Content-Length</c> that is not a number, exit 8 - else <see langword="null" />.
/// </param>
internal readonly record struct HttpProxyTunnelReply(int StatusCode, string? FailureMessage)
{
    private readonly IReadOnlyList<string>? _proxyAuthenticate;
    private readonly string? _messageWhenClosed;

    /// <summary>
    /// Gets the status code on the reply's first line, or <c>0</c>.
    /// </summary>
    public int StatusCode { get; } = StatusCode;

    /// <summary>
    /// Gets the message curl prints when it gives up on the reply, or <see langword="null" /> for a complete reply.
    /// </summary>
    public string? FailureMessage { get; } = FailureMessage;

    /// <summary>
    /// Gets the exit code that goes with <see cref="FailureMessage" />:
    /// <see cref="CurlExitCode.RecvError" /> (56) unless the reply says otherwise.
    /// </summary>
    public CurlExitCode FailureExitCode { get; init; } = CurlExitCode.RecvError;

    /// <summary>
    /// Gets the value of every <c>Proxy-Authenticate</c> field, verbatim apart from the blanks
    /// around it, in the order received; empty when there is none.
    /// </summary>
    public IReadOnlyList<string> ProxyAuthenticate
    {
        get => _proxyAuthenticate ?? [];
        init => _proxyAuthenticate = value;
    }

    /// <summary>
    /// Gets the length of the body after the header block, as the last valid
    /// <c>Content-Length</c> gives it; <c>0</c> when there is none.
    /// </summary>
    public long ContentLength { get; init; }

    /// <summary>
    /// Gets a value indicating whether the reply says where its body ends, by a <c>Content-Length</c>
    /// or a chunked <c>Transfer-Encoding</c>.
    /// </summary>
    public bool HasBodyLength { get; init; }

    /// <summary>
    /// Gets the reply's head exactly as read, from its status line to the blank line that
    /// ends it; for a reply curl gives up on, the lines that had ended before (measured, STD-564), or the
    /// first line alone when that is empty or no HTTP status line, which curl writes before it refuses it (BL-7581).
    /// </summary>
    public ReadOnlyMemory<byte> Head { get; init; }

    /// <summary>
    /// Gets the line, as read, that the reply was refused at, which curl writes as a <c>-v</c> header-in line
    /// though the head does not hold it: a header line that holds no colon, or any line that holds a NUL byte
    /// or a stray carriage return (STD-564); empty otherwise.
    /// </summary>
    public ReadOnlyMemory<byte> RefusedLine { get; init; }

    /// <summary>
    /// Gets a value indicating whether curl writes no <c>-v</c> line for <see cref="FailureMessage" />, as for a
    /// reply whose first line is empty (measured with curl 8.24.0, BL-7581).
    /// </summary>
    public bool FailsWithoutVerboseLine { get; init; }

    /// <summary>
    /// Gets how many header lines <see cref="Head" /> holds, as curl 8.24.0 counts them for <c>%{num_headers}</c>: every
    /// ended line with a colon, a first line that has one included (<c>garbage: x</c>, <c>HTTP/1.1 403 a:b</c>), but not
    /// the continuation of a folded line (measured on Windows and Linux, BL-7587). The same count goes toward curl's
    /// limit of 5000 response headers (measured, BL-1609 Notes); <c>0</c> for an empty head.
    /// </summary>
    public int HeaderCount
    {
        get
        {
            var count = 0;
            var isFirstLine = true;
            var rest = Head.Span;
            for (var lineEnd = rest.IndexOf((byte)'\n'); lineEnd >= 0; lineEnd = rest.IndexOf((byte)'\n'))
            {
                var line = rest[..lineEnd];
                count += line.Contains((byte)':') && (isFirstLine || !ContinuesTheLineBefore(line)) ? 1 : 0;
                isFirstLine = false;
                rest = rest[(lineEnd + 1)..];
            }

            return count;
        }
    }

    private static bool ContinuesTheLineBefore(ReadOnlySpan<byte> line) => line[0] is (byte)' ' or (byte)'\t';

    /// <summary>
    /// Gets a value indicating whether the proxy closed the connection after part of the head had arrived.
    /// </summary>
    public bool HeadWasCutByClose { get; init; }

    /// <summary>
    /// Gets the message for the proxy closing the connection before the reply or its body has ended:
    /// <see cref="HttpProxyTunnel.ConnectAbortedMessage" /> unless <see cref="ProxyConnectClosure.Judge" /> says otherwise.
    /// </summary>
    public string MessageWhenClosed
    {
        get => _messageWhenClosed ?? HttpProxyTunnel.ConnectAbortedMessage;
        init => _messageWhenClosed = value;
    }

    /// <summary>
    /// Gets a value indicating whether the reply drew curl's <c>authproblem</c>, which ends the tunnel
    /// (<see cref="ConnectTunnelVerboseLines.DrawsAuthenticationProblem" />); set once the reply is judged against what the
    /// CONNECT sent.
    /// </summary>
    public bool DrewAuthenticationProblem { get; init; }

    /// <summary>
    /// Gets a value indicating whether the body is <c>Transfer-Encoding: chunked</c>, so it ends
    /// with its last chunk and trailer rather than after <see cref="ContentLength" /> bytes.
    /// </summary>
    public bool IsChunked { get; init; }

    /// <summary>
    /// Gets a value indicating whether another CONNECT can follow on the same connection once
    /// the body is read - <see cref="ContentLength" /> bytes, or the chunked body when
    /// <see cref="IsChunked" />: no <c>Connection: close</c> or <c>Proxy-Connection: close</c>,
    /// as curl 8.21.0 closes on either and keeps the connection otherwise, chunked or not (BL-862 Notes).
    /// </summary>
    public bool LeavesConnectionReusable { get; init; }

    /// <summary>
    /// Gets a value indicating whether the proxy opened the tunnel: a complete reply with a
    /// status from 200 to 299, as curl 8.21.0 accepts (measured: 299 opens it, 300 does not).
    /// </summary>
    public bool OpensTunnel => FailureMessage is null && StatusCode is >= 200 and <= 299;

    /// <summary>
    /// Gets a value indicating whether the proxy opened a CONNECT-UDP tunnel: a complete reply
    /// with status 101 or one from 200 to 299, as curl 8.22.0 accepts both a
    /// <c>101 Switching Protocols</c> and a <c>200 OK</c> (measured, BL-942).
    /// </summary>
    public bool OpensUdpTunnel => OpensTunnel || (FailureMessage is null && StatusCode == 101);

    /// <summary>
    /// Gets a value indicating whether the reply upgrades the connection to <c>connect-udp</c> as RFC 9298
    /// section 3.3 requires of an extension's tunnel: a complete <c>101</c> whose <c>Connection</c> field names
    /// <c>Upgrade</c> and whose <c>Upgrade</c> field names <c>connect-udp</c>.
    /// </summary>
    public bool UpgradesToConnectUdp =>
        FailureMessage is null && StatusCode == 101 && NamesToken("Connection", "Upgrade") && NamesToken("Upgrade", "connect-udp");

    private bool NamesToken(string fieldName, string token) =>
        System.Text.Encoding.Latin1.GetString(Head.Span).Split('\n').Any(line =>
            line.StartsWith(fieldName + ":", StringComparison.OrdinalIgnoreCase)
            && line[(fieldName.Length + 1)..].Split(',').Any(listed => listed.Trim().Equals(token, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Creates the reply curl gives up on with exit 56, with its message.
    /// </summary>
    /// <param name="failureMessage">The message curl prints.</param>
    /// <returns>A reply with status code <c>0</c> and the message.</returns>
    public static HttpProxyTunnelReply Failed(string failureMessage) => new(0, failureMessage);
}
