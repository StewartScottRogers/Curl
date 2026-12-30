using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Opens a tunnel through an HTTP proxy: writes the CONNECT request curl 8.21.0 writes and
/// reads the proxy's reply up to the end of its header block.
/// </summary>
/// <remarks>
/// The reply is read one byte at a time, so no byte after the header block is taken off the
/// connection: whatever follows belongs to the tunnel, such as the TLS handshake.
/// </remarks>
internal static class HttpProxyTunnel
{
    /// <summary>
    /// Builds the CONNECT request for <paramref name="host" /> and <paramref name="port" /> through <paramref name="proxy" />.
    /// </summary>
    /// <param name="host">The host the tunnel reaches: the URL's, or the one a <c>--connect-to</c> mapping gives (measured).</param>
    /// <param name="port">The port the tunnel reaches.</param>
    /// <param name="proxy">The proxy, whose kind picks HTTP/1.0 or HTTP/1.1.</param>
    /// <param name="options">The <c>User-Agent</c> and the <c>--proxy-header</c> values.</param>
    /// <param name="proxyAuthorization">
    /// The <c>Proxy-Authorization</c> value, such as <c>Basic dTpw</c>, or <see langword="null" /> to send none.
    /// </param>
    /// <returns>
    /// The request bytes: curl's own headers in its order, each left out when a
    /// <c>--proxy-header</c> value names it, then the proxy header lines, ending with the
    /// empty line (BL-347 Notes).
    /// </returns>
    public static byte[] BuildConnectRequest(string host, int port, ProxyEndpoint proxy, HttpProxyTunnelOptions options, string? proxyAuthorization)
    {
        var authority = FormatAuthority(WithoutZoneId(host), port);
        var version = proxy.Kind == ProxyKind.Http10 ? "HTTP/1.0" : "HTTP/1.1";
        HttpProxyTunnelHeader[] proxyHeaders = ProxyHeadersOf(proxy, options);
        var request = new StringBuilder()
            .Append(CultureInfo.InvariantCulture, $"CONNECT {authority} {version}\r\n");

        AppendUnlessNamed(request, proxyHeaders, "Host", authority);
        AppendUnlessNamed(request, proxyHeaders, "Proxy-Authorization", proxyAuthorization);
        AppendUnlessNamed(request, proxyHeaders, "User-Agent", UserAgentText(options));
        AppendUnlessNamed(request, proxyHeaders, "Proxy-Connection", "Keep-Alive");
        return EndRequest(request, proxyHeaders);
    }

    /// <summary>
    /// Builds the CONNECT-UDP request (RFC 9298) for <paramref name="host" /> and
    /// <paramref name="port" /> through <paramref name="proxy" />, as curl 8.22.0 sends it over
    /// HTTP/1.x (measured, BL-942): a <c>GET</c> of the proxy's
    /// <c>/.well-known/masque/udp/&lt;host&gt;/&lt;port&gt;/</c> in absolute form, <c>Host</c>
    /// naming the proxy, then, in curl 8.24.0's order (measured, BL-7501), <c>Proxy-Connection</c>,
    /// <c>Connection: Upgrade</c>, <c>Upgrade: connect-udp</c>, <c>Proxy-Authorization</c>,
    /// <c>Capsule-Protocol: ?1</c>, <c>User-Agent</c> and the <c>--proxy-header</c> lines.
    /// </summary>
    /// <param name="host">The host the tunnel reaches; an IPv6 literal goes without brackets, its colons percent-encoded.</param>
    /// <param name="port">The port the tunnel reaches.</param>
    /// <param name="proxy">The proxy, whose kind picks <c>http</c> or <c>https</c> and HTTP/1.0 or HTTP/1.1.</param>
    /// <param name="options">The <c>User-Agent</c> and the <c>--proxy-header</c> values.</param>
    /// <param name="proxyAuthorization">The <c>Proxy-Authorization</c> value, or <see langword="null" /> to send none.</param>
    /// <returns>The request bytes, ending with the empty line.</returns>
    public static byte[] BuildConnectUdpRequest(string host, int port, ProxyEndpoint proxy, HttpProxyTunnelOptions options, string? proxyAuthorization)
    {
        var proxyAuthority = FormatAuthority(proxy.Host, proxy.Port);
        var scheme = proxy.Kind == ProxyKind.Https ? "https" : "http";
        var version = proxy.Kind == ProxyKind.Http10 ? "HTTP/1.0" : "HTTP/1.1";
        HttpProxyTunnelHeader[] proxyHeaders = ProxyHeadersOf(proxy, options);
        var target = ConnectUdpPath(host, port);
        var request = new StringBuilder()
            .Append(CultureInfo.InvariantCulture, $"GET {scheme}://{proxyAuthority}{target} {version}\r\n");

        AppendUnlessNamed(request, proxyHeaders, "Host", proxyAuthority);
        AppendUnlessNamed(request, proxyHeaders, "Proxy-Connection", "Keep-Alive");
        AppendUnlessNamed(request, proxyHeaders, "Connection", "Upgrade");
        AppendUnlessNamed(request, proxyHeaders, "Upgrade", "connect-udp");
        AppendUnlessNamed(request, proxyHeaders, "Proxy-Authorization", proxyAuthorization);
        AppendUnlessNamed(request, proxyHeaders, "Capsule-Protocol", "?1");
        AppendUnlessNamed(request, proxyHeaders, "User-Agent", UserAgentText(options));
        return EndRequest(request, proxyHeaders);
    }

    /// <summary>The well-known path of a CONNECT-UDP request to <paramref name="host" />:<paramref name="port" /> (RFC 9298 section 2).</summary>
    internal static string ConnectUdpPath(string host, int port) =>
        string.Create(CultureInfo.InvariantCulture, $"/.well-known/masque/udp/{Uri.EscapeDataString(host.Trim('[', ']'))}/{port}/");

    // The --proxy-header values both tunnel requests carry: none when the transfer's proxy says so
    // (ADR-1511).
    private static HttpProxyTunnelHeader[] ProxyHeadersOf(ProxyEndpoint proxy, HttpProxyTunnelOptions options) =>
        proxy.SendsNoCustomConnectHeaders
            ? []
            : [.. options.ProxyHeaders
                .Select(value => HttpProxyTunnelHeader.Parse(RequestText(value, options)))
                .Where(header => !(proxy.WithholdsCredentialConnectHeaders && header.NamesCredential))];

    // The User-Agent both tunnel requests send, null for none.
    private static string? UserAgentText(HttpProxyTunnelOptions options) =>
        options.UserAgent is { } userAgent ? RequestText(userAgent, options) : null;

    // The --proxy-header lines, the empty line, and the request as Latin-1 bytes.
    private static byte[] EndRequest(StringBuilder request, HttpProxyTunnelHeader[] proxyHeaders)
    {
        foreach (var sentLine in proxyHeaders.Select(header => header.SentLine).OfType<string>())
        {
            request.Append(sentLine).Append("\r\n");
        }

        request.Append("\r\n");
        return Encoding.Latin1.GetBytes(request.ToString());
    }

    // Appends "name: value" unless value is null or a --proxy-header value names the header.
    private static void AppendUnlessNamed(StringBuilder request, HttpProxyTunnelHeader[] proxyHeaders, string name, string? value)
    {
        if (value is { Length: > 0 } && !proxyHeaders.Any(header => header.Names(name)))
        {
            request.Append(CultureInfo.InvariantCulture, $"{name}: {value}\r\n");
        }
    }

    // Command-line text as its bytes in the options' CommandLineTextEncoding, one character per
    // byte, so the request's closing Latin-1 step puts those bytes on the wire (ADR-0067).
    private static string RequestText(string text, HttpProxyTunnelOptions options) =>
        Encoding.Latin1.GetString(EncodeKeepingEscapedBytes(text, options.CommandLineTextEncoding));

    // Text as bytes in encoding, with each lone surrogate from U+DC80 to U+DCFF (a header-file
    // byte UTF-8 could not read, CGR-020) given as that byte; same rule as the HTTP head.
    private static byte[] EncodeKeepingEscapedBytes(string text, Encoding encoding)
    {
        List<byte> bytes = [];
        int runStart = 0;
        for (int index = 0; index < text.Length; index++)
        {
            if (text[index] is >= '\uDC80' and <= '\uDCFF' && !char.IsHighSurrogate(text[Math.Max(index - 1, 0)]))
            {
                bytes.AddRange(encoding.GetBytes(text[runStart..index]));
                bytes.Add((byte)(text[index] - 0xDC00));
                runStart = index + 1;
            }
        }

        bytes.AddRange(encoding.GetBytes(text[runStart..]));
        return [.. bytes];
    }

    /// <summary>
    /// The most bytes one line of the reply may hold, its CR and LF included, before curl
    /// 8.21.0 gives up with <c>CONNECT response too large</c> (measured: 16383 is read).
    /// </summary>
    public const int MaximumLineBytes = 16383;

    /// <summary>
    /// The most bytes the lines curl has taken of the reply's header block may hold, each with its
    /// continuations unfolded, before curl 8.24.0 gives up with <c>Too large response headers</c>,
    /// keeping and counting the line that crossed it (measured on Windows and Linux, BL-7637).
    /// </summary>
    public const int MaximumHeaderBytes = 307200;

    /// <summary>
    /// Reads the proxy's reply to CONNECT up to and including the empty line that ends its
    /// header block, and returns the status code on its first line and the fields curl acts on.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// The status code, with the <c>Proxy-Authenticate</c> values, the body length and whether the
    /// connection can carry another CONNECT; or the exit 56 message when the proxy closed the connection before the
    /// header block ended or sent more than curl reads. A read that fails with a socket error,
    /// wherever in the head it comes, is <see cref="CurlSocketErrorText.ReceiveFailure(IOException)" />'s
    /// <c>Recv failure: ...</c>, keeping the lines curl had taken, as curl 8.24.0's socket filter words
    /// it (BL-1449, BL-7636); a TLS end without <c>close_notify</c> after a byte, or a reset on a CONNECT
    /// resent on a connection the proxy had closed, is <c>Proxy CONNECT aborted</c>; any other exception
    /// the read throws escapes.
    /// </returns>
    public static ValueTask<HttpProxyTunnelReply> ReadReplyAsync(IConnection connection, CancellationToken cancellationToken) =>
        ReadReplyAsync(connection, forConnectUdp: false, ignoresHeaderLinesWithoutColon: false, cancellationToken);

    /// <summary>
    /// Reads the proxy's reply to CONNECT, or to CONNECT-UDP when <paramref name="forConnectUdp" />
    /// is set, up to and including the empty line that ends its header block.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="forConnectUdp">
    /// <see langword="true" /> for a CONNECT-UDP reply, whose <c>101</c> ignores <c>Content-Length</c>
    /// as a <c>2xx</c> does (curl 8.21.0's <c>lib/cf-h1-proxy.c</c>, BL-1399).
    /// </param>
    /// <param name="ignoresHeaderLinesWithoutColon">
    /// <see langword="true" /> when the tunnel is for a scheme that is not HTTP, WebSocket or their TLS
    /// forms: a header line with no colon after an HTTP status line is then skipped and the tunnel is
    /// kept, as curl 8.23.0 does for <c>ftp</c>, <c>imap</c>, <c>telnet</c> and the like (STD-260). Otherwise
    /// it ends the read with exit 43, <see cref="InvalidResponseHeader" />, keeping the status and the head before the line.
    /// </param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// The reply as <see cref="ReadReplyAsync(IConnection, CancellationToken)" /> returns it; a
    /// reply whose status does not ignore <c>Content-Length</c> (<see cref="IgnoresBodyFields" />)
    /// and whose <c>Content-Length</c> is not a number is exit 8
    /// <see cref="UnsupportedContentLength" />, its head ending with that field's line; a header
    /// line holding a NUL byte is exit 8 <see cref="NulByteInHeader" />, its head the lines before it.
    /// </returns>
    public static ValueTask<HttpProxyTunnelReply> ReadReplyAsync(IConnection connection, bool forConnectUdp, bool ignoresHeaderLinesWithoutColon, CancellationToken cancellationToken) =>
        ReadReplyAsync(connection, forConnectUdp, ignoresHeaderLinesWithoutColon, resendsOnSameConnection: false, cancellationToken);

    /// <summary>
    /// Reads the proxy's reply to CONNECT as <see cref="ReadReplyAsync(IConnection, bool, bool, CancellationToken)" /> does.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="forConnectUdp"><see langword="true" /> for a CONNECT-UDP reply.</param>
    /// <param name="ignoresHeaderLinesWithoutColon"><see langword="true" /> when a header line with no colon is skipped.</param>
    /// <param name="resendsOnSameConnection">
    /// <see langword="true" /> when this CONNECT answers a challenge on the connection the refused one used, which the proxy
    /// closed after a refusal with no body length: a read that fails with a socket error before its first byte is then
    /// <c>Proxy CONNECT aborted</c> and not <c>Recv failure: ...</c>, as curl 8.24.0 words it on every platform (STD-494).
    /// </param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The reply.</returns>
    public static ValueTask<HttpProxyTunnelReply> ReadReplyAsync(IConnection connection, bool forConnectUdp, bool ignoresHeaderLinesWithoutColon, bool resendsOnSameConnection, CancellationToken cancellationToken) =>
        ReadReplyAsync(connection, forConnectUdp, ignoresHeaderLinesWithoutColon, resendsOnSameConnection, new ConnectReplyHeadOutput(null), cancellationToken);

    /// <summary>
    /// Reads the proxy's reply to CONNECT as <see cref="ReadReplyAsync(IConnection, bool, bool, bool, CancellationToken)" /> does,
    /// writing its status line to <paramref name="headOutput" /> as soon as that line has ended (BL-7619).
    /// </summary>
    /// <returns>As the other overload, or the exit 23 reply when the status line could not be written.</returns>
    public static async ValueTask<HttpProxyTunnelReply> ReadReplyAsync(IConnection connection, bool forConnectUdp, bool ignoresHeaderLinesWithoutColon, bool resendsOnSameConnection, ConnectReplyHeadOutput headOutput, CancellationToken cancellationToken)
    {
        var header = new List<byte>();
        var oneByte = new byte[1];
        var lineStart = 0;
        var size = new ConnectReplyHeadSize();
        try
        {
            while (await connection.ReadAsync(oneByte, cancellationToken).ConfigureAwait(false) == 1)
            {
                header.Add(oneByte[0]);
                if (ReplyAfterLatestByte(header, ref lineStart, size, forConnectUdp, ignoresHeaderLinesWithoutColon) is { } reply)
                {
                    return reply;
                }

                if (await headOutput.WriteStatusLineAsync(header, lineStart).ConfigureAwait(false) is { } writeFailure)
                {
                    return writeFailure;
                }
            }
        }
        catch (IOException failure) when (IsWordedAsTheReadFailure(header, failure, resendsOnSameConnection) && ReadFailureText(failure) is { } receiveFailure)
        {
            return GivenUpReply(header, TakenByCurl(header, lineStart), receiveFailure);
        }
        catch (IOException failure) when (ReadFailureText(failure) is not null)
        {
            // Part of the head arrived: curl words it as an aborted CONNECT.
            return GivenUpReply(header, lineStart, ConnectAbortedMessage);
        }
        catch (OperationCanceledException canceled) when (lineStart > 0)
        {
            canceled.Data[CutShortReplyKey] = GivenUpReply(header, TakenByCurl(header, lineStart), ConnectAbortedMessage);
            throw;
        }

        return ReplyAfterClose(header, lineStart, size);
    }

    // The reply for a proxy that closed before the head ended: curl then takes the lines it was holding back, unless the
    // close cut a continuation of them, and they may cross the total limit (measured, BL-7637).
    private static HttpProxyTunnelReply ReplyAfterClose(List<byte> header, int lineStart, ConnectReplyHeadSize size) =>
        (IsCutInAContinuation(header, lineStart) ? null : TooLargeReply(header, lineStart, size))
        ?? GivenUpReply(header, lineStart, ConnectAbortedMessage) with { HeadWasCutByClose = true };

    // The exit 56 reply when the lines before endedBytes, which curl has just taken, make the head too large, else null.
    private static HttpProxyTunnelReply? TooLargeReply(List<byte> header, int endedBytes, ConnectReplyHeadSize size)
    {
        var bytes = size.Through(header, endedBytes);
        return bytes > MaximumHeaderBytes
            ? GivenUpReply(header, endedBytes, string.Create(CultureInfo.InvariantCulture, $"Too large response headers: {bytes} > {MaximumHeaderBytes}"))
            : null;
    }

    // How many of the ended lines' bytes curl has taken: a line with its continuations is taken once a byte of the next
    // line has arrived, so a time limit leaves the last one out until then (BL-7606).
    private static int TakenByCurl(List<byte> header, int endedBytes)
    {
        var taken = endedBytes;
        while (taken > 0 && !ConnectReplyHeadOutput.IsFollowedByANewLine(header, taken))
        {
            taken = CollectionsMarshal.AsSpan(header)[..(taken - 1)].LastIndexOf((byte)'\n') + 1;
        }

        return taken;
    }

    // Where a cancellation that came in the middle of a reply's head carries the lines that had ended.
    private const string CutShortReplyKey = "Curl.HttpProxyTunnel.CutShortReply";

    /// <summary>
    /// Gives the reply whose head <paramref name="canceled" /> cut short after at least one line had ended, or
    /// <see langword="null" /> when no line had.
    /// </summary>
    internal static HttpProxyTunnelReply? ReplyCutShortBy(OperationCanceledException canceled) =>
        canceled.Data[CutShortReplyKey] as HttpProxyTunnelReply?;

    // The exit 56 reply for a head that did not end: curl 8.24.0 keeps the status and the lines that had ended
    // before, so %{http_connect}, %{num_headers}, -v and -i show them (measured, STD-564). One cut in the middle of a
    // continuation takes the lines it continues with it, which curl was still holding (measured, BL-7632).
    private static HttpProxyTunnelReply GivenUpReply(List<byte> header, int lineStart, string message)
    {
        var keptBytes = IsCutInAContinuation(header, lineStart) ? StartOfFoldedLine(header, lineStart) : lineStart;
        var endedLines = header[..keptBytes];
        return new(keptBytes == 0 ? 0 : ParseStatusCode(header), message)
        {
            Head = endedLines.ToArray(),
            ProxyAuthenticate = [.. HeaderFields(endedLines).Where(field => field.Name.Equals("Proxy-Authenticate", StringComparison.OrdinalIgnoreCase)).Select(field => field.Value)],
        };
    }

    // Whether the line from lineStart has begun, not ended, and starts with a space or tab.
    private static bool IsCutInAContinuation(List<byte> header, int lineStart) =>
        lineStart < header.Count && header[^1] != '\n' && header[lineStart] is (byte)' ' or (byte)'\t';

    // Whether a failed read is reported in its own words: curl 8.24.0 says Recv failure for a reset wherever in the head
    // it comes, sent at once or after the bytes were read (STD-262, BL-7636, measured on Windows and Linux). A TLS end
    // without close_notify keeps "Proxy CONNECT aborted" once a byte has arrived; so does any reset on a connection the
    // proxy closed after refusing the CONNECT this one resends, whatever it had left unread of the refusal's body
    // (STD-494, measured with curl 8.24.0).
    private static bool IsWordedAsTheReadFailure(List<byte> header, IOException failure, bool resendsOnSameConnection) =>
        !resendsOnSameConnection
        && (header.Count == 0 || failure is not MissingCloseNotifyException);

    // The text curl reports for a failed read of the reply, or null when the failure is neither
    // a socket error nor a TLS end without close_notify (BL-5092: that is exit 56, not 2).
    internal static string? ReadFailureText(IOException failure) =>
        failure is MissingCloseNotifyException ? failure.Message : CurlSocketErrorText.ReceiveFailure(failure);

    // The reply once the byte just added ends it, or null while more is to be read; a line
    // holding nothing but an optional CR ends the block, as curl accepts bare LF line endings.
    private static HttpProxyTunnelReply? ReplyAfterLatestByte(List<byte> header, ref int lineStart, ConnectReplyHeadSize size, bool forConnectUdp, bool ignoresHeaderLinesWithoutColon)
    {
        // A first byte that folds onto nothing is when curl takes the lines before it, and counts them.
        if (ConnectReplyHeadOutput.IsFollowedByANewLine(header, lineStart) && TooLargeReply(header, lineStart, size) is { } tooLarge)
        {
            return tooLarge;
        }

        var lineBytes = header.Count - lineStart;
        if (lineBytes > MaximumLineBytes)
        {
            return GivenUpReply(header, lineStart, "CONNECT response too large");
        }

        return header[^1] == '\n' ? ReplyAfterLineEnd(header, ref lineStart, size, forConnectUdp, ignoresHeaderLinesWithoutColon) : null;
    }

    // The reply once the LF just added ends a line, or null while more is to be read.
    private static HttpProxyTunnelReply? ReplyAfterLineEnd(List<byte> header, ref int lineStart, ConnectReplyHeadSize size, bool forConnectUdp, bool ignoresHeaderLinesWithoutColon)
    {
        if (ReplyEndingTheHead(header, lineStart, size, forConnectUdp) is { } endingReply)
        {
            return endingReply;
        }

        return ReplyAfterHeaderLine(header, ref lineStart, ignoresHeaderLinesWithoutColon);
    }

    // The reply when the line that just ended holds a NUL byte or a stray CR, or is empty - the end of the head, which
    // may make it too large, or a refused first line - else null.
    private static HttpProxyTunnelReply? ReplyEndingTheHead(List<byte> header, int lineStart, ConnectReplyHeadSize size, bool forConnectUdp)
    {
        if (header.IndexOf(0, lineStart) >= 0)
        {
            return RefusedByteReply(header, lineStart, NulByteInHeader);
        }

        if (HoldsStrayCarriageReturn(header, lineStart))
        {
            return RefusedByteReply(header, lineStart, CarriageReturnInHeader);
        }

        if (!IsEmptyLine(header, lineStart))
        {
            return null;
        }

        return lineStart == 0 ? EmptyFirstLineReply(header) : TooLargeReply(header, header.Count, size) ?? ParseReply(header, forConnectUdp);
    }

    // The failure for a line that ended inside the head and is refused, or null after moving
    // lineStart past it while more is to be read.
    private static HttpProxyTunnelReply? ReplyAfterHeaderLine(List<byte> header, ref int lineStart, bool ignoresHeaderLinesWithoutColon)
    {
        if (lineStart == 0 && ParseStatusCode(header) == 0)
        {
            return NotAStatusLineReply(header);
        }

        if (RefusalOfLineWithoutColon(header, lineStart, ignoresHeaderLinesWithoutColon) is { } refusal)
        {
            return refusal;
        }

        lineStart = header.Count;
        return null;
    }

    // The failure for a header line with no colon, or null when the line has one, or is skipped
    // because the tunnel is for a scheme that is not HTTP and the reply began with a status line.
    private static HttpProxyTunnelReply? RefusalOfLineWithoutColon(List<byte> header, int lineStart, bool ignoresHeaderLinesWithoutColon) =>
        IsHeaderLineWithoutColon(header, lineStart) && !ignoresHeaderLinesWithoutColon
            ? HeaderLineWithoutColonReply(header, lineStart)
            : null;

    /// <summary>
    /// The message curl 8.23.0 fails a reply with once a line after the first has ended that is neither a
    /// folded continuation (starting with a space or tab) nor holds a colon (measured, upstream test750,
    /// BL-1857, CGR-081/BL-3610, STD-260): exit 43 keeping the status after an HTTP status line, unless the
    /// tunnel is for a scheme that is not HTTP, which skips the line; exit 8 for a first line that is no
    /// <c>HTTP/1.0</c> or <c>HTTP/1.1</c> status line, as soon as it has ended (STD-376).
    /// </summary>
    internal const string InvalidResponseHeader = "Invalid response header";

    /// <summary>
    /// The message curl 8.21.0 fails a reply with, exit 8, once a header line holding a NUL byte
    /// has ended (<c>lib/http.c</c>'s <c>verify_header</c>, upstream test2107, BL-1975).
    /// </summary>
    internal const string NulByteInHeader = "NUL byte in header";

    // The reply for a header line with no colon that curl refuses: exit 43 keeping the status
    // and the head up to the line (curl 8.23.0, measured, STD-260), with the line itself for -v (curl 8.24.0, STD-564).
    // The first line was a status line.
    private static HttpProxyTunnelReply HeaderLineWithoutColonReply(List<byte> header, int lineStart) =>
        new(ParseStatusCode(header), InvalidResponseHeader)
        {
            FailureExitCode = CurlExitCode.BadFunctionArgument,
            Head = header[..lineStart].ToArray(),
            RefusedLine = header[lineStart..].ToArray(),
        };

    // The exit 8 reply for a first line that is no HTTP/1.0 or HTTP/1.1 status line (SSH-2.0-OpenSSH,
    // HTTP/2 200, HTTP/1.1 2000 OK): curl 8.23.0 refuses it as an invalid response header, so
    // %{http_connect} stays 000 (STD-376). The line is the head: curl 8.24.0 writes it to -i and -D and counts it in
    // %{size_header} before it refuses it, on Windows and Linux (measured, BL-7581).
    private static HttpProxyTunnelReply NotAStatusLineReply(List<byte> header) =>
        HttpProxyTunnelReply.Failed(InvalidResponseHeader) with
        {
            FailureExitCode = CurlExitCode.WeirdServerReply,
            Head = header.ToArray(),
        };

    /// <summary>
    /// The message curl 8.24.0 fails a reply with, exit 8, when its first line is empty (measured, BL-7581).
    /// </summary>
    internal const string WeirdServerReply = "Weird server reply";

    // The exit 8 reply for an empty first line, which curl 8.24.0 writes and counts as the head and
    // refuses without a -v line of its own (measured on Windows and Linux, BL-7581).
    private static HttpProxyTunnelReply EmptyFirstLineReply(List<byte> header) =>
        HttpProxyTunnelReply.Failed(WeirdServerReply) with
        {
            FailureExitCode = CurlExitCode.WeirdServerReply,
            FailsWithoutVerboseLine = true,
            Head = header.ToArray(),
        };

    /// <summary>
    /// The message curl 8.24.0 fails a reply with, exit 8, once a header line holding a carriage return
    /// anywhere but before its line feed has ended (measured, STD-564).
    /// </summary>
    internal const string CarriageReturnInHeader = "Carriage return found in header";

    // A line with a CR anywhere but just before its LF, its first byte included; curl 8.24.0 refuses the first line for
    // one as it does a later line, before it looks for a status (measured, BL-7581, BL-7626).
    private static bool HoldsStrayCarriageReturn(List<byte> header, int lineStart)
    {
        var carriageReturn = header.IndexOf((byte)'\r', lineStart);
        return carriageReturn >= 0 && carriageReturn != header.Count - 2;
    }

    // The exit 8 reply for a header line holding a refused byte: curl 8.24.0 writes the line to -v and keeps the
    // status of the lines before it, which are the head (measured, STD-564). It holds a line back until the next one
    // shows it is not folded, so a refused continuation takes the lines it continues with it: -v shows them as one
    // line, the head does not hold them, and a status line lost that way leaves no status (measured, BL-7626).
    private static HttpProxyTunnelReply RefusedByteReply(List<byte> header, int lineStart, string message)
    {
        var refusedStart = StartOfFoldedLine(header, lineStart);
        var refused = header[refusedStart..].ToArray();
        return new(refusedStart == 0 ? 0 : ParseStatusCode(header), message)
        {
            FailureExitCode = CurlExitCode.WeirdServerReply,
            Head = header[..refusedStart].ToArray(),
            RefusedLine = refusedStart == lineStart ? refused : ConnectTunnelVerboseLines.UnfoldedHead(refused),
        };
    }

    // Where the line that the line at lineStart belongs to begins: lineStart itself, unless it starts with a space
    // or tab and so continues an earlier one.
    private static int StartOfFoldedLine(List<byte> header, int lineStart)
    {
        var start = lineStart;
        while (start > 0 && header[start] is (byte)' ' or (byte)'\t')
        {
            start = header.LastIndexOf((byte)'\n', start - 2) + 1;
        }

        return start;
    }

    // The line from lineStart to the LF just read follows the status line, does not start with
    // a space or tab, and holds no colon: curl's header list refuses it.
    private static bool IsHeaderLineWithoutColon(List<byte> header, int lineStart) =>
        lineStart > 0 && header[lineStart] is not ((byte)' ' or (byte)'\t') && header.IndexOf((byte)':', lineStart) < 0;

    // The line from lineStart to the LF just read holds nothing but that LF, or a CR and it.
    private static bool IsEmptyLine(List<byte> header, int lineStart) =>
        header.Count - lineStart == 1 || (header.Count - lineStart == 2 && header[lineStart] == '\r');

    /// <summary>
    /// The message curl 8.21.0 fails a reply with, exit 8, when its status does not ignore
    /// <c>Content-Length</c> and the value is not a number (measured, BL-1399).
    /// </summary>
    internal const string UnsupportedContentLength = "Unsupported Content-Length value";

    /// <summary>
    /// Decides whether curl 8.21.0 ignores a reply's <c>Content-Length</c> and
    /// <c>Transfer-Encoding</c>, as RFC 9110 section 9.3.6 has a client do for a <c>2xx</c> to
    /// CONNECT: any <c>2xx</c>, and for CONNECT-UDP a <c>101</c> too (<c>lib/cf-h1-proxy.c</c>).
    /// </summary>
    /// <param name="statusCode">The reply's status code.</param>
    /// <param name="forConnectUdp">Whether the reply answers CONNECT-UDP.</param>
    /// <returns><see langword="true" /> when the fields are ignored.</returns>
    internal static bool IgnoresBodyFields(int statusCode, bool forConnectUdp) =>
        statusCode / 100 == 2 || (forConnectUdp && statusCode == 101);

    // The status code and the fields curl 8.21.0 acts on after a CONNECT: Proxy-Authenticate,
    // Content-Length, Connection and Proxy-Connection close, and a chunked Transfer-Encoding;
    // or exit 8 at the first Content-Length that is not a number, unless the status ignores it.
    private static HttpProxyTunnelReply ParseReply(List<byte> header, bool forConnectUdp)
    {
        var statusCode = ParseStatusCode(header);
        var readsContentLength = !IgnoresBodyFields(statusCode, forConnectUdp);
        List<string> proxyAuthenticate = [];
        var framing = new HttpProxyTunnelBodyFraming();
        var reusable = true;
        foreach (var (name, value, lineEnd) in HeaderFields(header))
        {
            switch (name.ToUpperInvariant())
            {
                case "PROXY-AUTHENTICATE":
                    proxyAuthenticate.Add(value);
                    break;
                case "CONTENT-LENGTH" when readsContentLength:
                    if (!framing.TryAddContentLength(value))
                    {
                        return UnsupportedContentLengthReply(statusCode, header, lineEnd);
                    }

                    break;
                case "CONNECTION" or "PROXY-CONNECTION":
                    reusable &= !HasToken(value, "close");
                    break;
                case "TRANSFER-ENCODING":
                    framing.AddTransferEncoding(value, readsContentLength);
                    break;
            }
        }

        return new HttpProxyTunnelReply(statusCode, null)
        {
            ProxyAuthenticate = proxyAuthenticate,
            ContentLength = framing.ContentLength,
            HasBodyLength = framing.HasBodyLength,
            IsChunked = framing.IsChunked,
            LeavesConnectionReusable = reusable & framing.EndsWithoutClosing,
            Head = header.ToArray(),
        };
    }

    // The exit 8 reply, its head the bytes up to the end of the offending line, as curl's -v
    // shows no reply line after it (measured, BL-1399). curl 8.24.0 keeps the status and counts the lines up to that one
    // (measured on Windows and Linux, BL-7587).
    private static HttpProxyTunnelReply UnsupportedContentLengthReply(int statusCode, List<byte> header, int lineEnd) =>
        new(statusCode, UnsupportedContentLength)
        {
            FailureExitCode = CurlExitCode.WeirdServerReply,
            Head = header[..lineEnd].ToArray(),
        };

    // The number a Content-Length value starts with, as curl's curlx_str_numblanks reads it - its
    // leading digits, the blanks before them already trimmed - or null when it starts with no
    // digit or overflows.
    internal static long? ContentLengthOf(string value)
    {
        var digits = value.Length - value.AsSpan().TrimStart("0123456789").Length;
        return long.TryParse(value.AsSpan(0, digits), NumberStyles.None, CultureInfo.InvariantCulture, out var length) ? length : null;
    }

    // Every "name: value" line after the status line, the value without the blanks around it,
    // and the offset just past the line's LF; a line with no colon, or nothing before it, is not
    // a field. The head ends with an LF, so every line has one.
    private static IEnumerable<(string Name, string Value, int LineEnd)> HeaderFields(List<byte> header)
    {
        var text = Encoding.Latin1.GetString([.. header]);
        for (var lineStart = text.IndexOf('\n', StringComparison.Ordinal) + 1; lineStart < text.Length;)
        {
            var lineEnd = text.IndexOf('\n', lineStart) + 1;
            var line = text[lineStart..(lineEnd - 1)];
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon > 0)
            {
                yield return (line[..colon], line[(colon + 1)..].Trim(' ', '\t', '\r'), lineEnd);
            }

            lineStart = lineEnd;
        }
    }

    // The comma-separated value names the token, compared without regard to case.
    internal static bool HasToken(string value, string token) =>
        value.Split(',').Any(item => item.Trim(' ', '\t').Equals(token, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Reads and discards the body of a reply that does not open the tunnel, so another
    /// CONNECT can follow on the same connection.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="length">The body's length, <see cref="HttpProxyTunnelReply.ContentLength" />.</param>
    /// <param name="messageWhenClosed">The message for the proxy closing first, <see cref="HttpProxyTunnelReply.MessageWhenClosed" />.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// <see langword="null" /> once every byte is read; else, as the connection cannot carry another CONNECT,
    /// <paramref name="messageWhenClosed" /> when the proxy closed it first, or
    /// <see cref="ConnectAbortedMessage" /> when reading failed.
    /// </returns>
    public static async ValueTask<string?> DiscardBodyAsync(IConnection connection, long length, string messageWhenClosed, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        try
        {
            for (var left = length; left > 0;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var read = await connection.ReadAsync(buffer.AsMemory(0, (int)Math.Min(left, buffer.Length)), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    return messageWhenClosed;
                }

                left -= read;
            }

            return null;
        }
        catch (IOException)
        {
            return ConnectAbortedMessage;
        }
    }

    /// <summary>
    /// Reads and discards the chunked body of a reply that does not open the tunnel, one byte
    /// at a time so the next reply stays on the connection, as curl 8.21.0 ignores a chunked
    /// <c>407</c>'s body before it sends the next CONNECT on the same connection (BL-862 Notes).
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="messageWhenClosed">The message for the proxy closing first, <see cref="HttpProxyTunnelReply.MessageWhenClosed" />.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// <see langword="null" /> once the body has ended; else the message curl prints:
    /// the chunk parser's for a malformed body, <paramref name="messageWhenClosed" /> when the proxy
    /// closed the connection first, <see cref="ConnectAbortedMessage" /> when reading it failed.
    /// </returns>
    public static async ValueTask<string?> DiscardChunkedBodyAsync(IConnection connection, string messageWhenClosed, CancellationToken cancellationToken)
    {
        var body = new HttpProxyTunnelChunkedBody();
        var oneByte = new byte[1];
        try
        {
            while (await connection.ReadAsync(oneByte, cancellationToken).ConfigureAwait(false) == 1)
            {
                if (!body.Accept(oneByte[0]))
                {
                    return body.MalformedMessage;
                }
            }
        }
        catch (IOException)
        {
            return ConnectAbortedMessage;
        }

        return messageWhenClosed;
    }

    /// <summary>The message curl prints, with exit 56, when the proxy closes or fails mid-reply.</summary>
    internal const string ConnectAbortedMessage = "Proxy CONNECT aborted";

    internal static string FormatAuthority(string host, int port) =>
        host.Contains(':', StringComparison.Ordinal) && !host.StartsWith('[')
            ? $"[{host}]:{port}"
            : $"{host}:{port}";

    /// <summary>
    /// Removes an IPv6 zone id (<c>%eth0</c>) from <paramref name="host" />, bracketed or not:
    /// curl 8.22.0 sends <c>CONNECT [fe80::1]:8080</c> and <c>Host: [fe80::1]:8080</c> for
    /// <c>http://[fe80::1%25eth0]:8080/</c> (measured, CGR-085).
    /// </summary>
    /// <param name="host">The tunnel's host, such as <c>fe80::1%eth0</c> or <c>[fe80::1%eth0]</c>.</param>
    /// <returns><paramref name="host" /> without its zone id, or unchanged when it has none.</returns>
    internal static string WithoutZoneId(string host)
    {
        var zoneStart = host.IndexOf('%', StringComparison.Ordinal);
        if (zoneStart < 0 || !host.Contains(':', StringComparison.Ordinal))
        {
            return host;
        }

        return host.EndsWith(']') ? $"{host[..zoneStart]}]" : host[..zoneStart];
    }

    private static int ParseStatusCode(List<byte> header)
    {
        // "HTTP/1.1 407 Proxy Authentication Required": the version, a space, exactly three
        // digits, then a space or the end of the line; anything else is status 0 (measured).
        // Only HTTP/1.0 and HTTP/1.1 count: HTTP/2, HTTP/2.0 and HTTP/1.2 are status 0 (CGR-080).
        var firstLine = Encoding.Latin1.GetString([.. header[..header.IndexOf((byte)'\n')]]).TrimEnd('\r');
        var parts = firstLine.Split(' ', 3);
        return parts.Length >= 2
            && IsHttp10OrHttp11(parts[0])
            && parts[1].Length == 3
            && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var statusCode)
                ? statusCode
                : 0;
    }

    private static bool IsHttp10OrHttp11(string version) => version is "HTTP/1.0" or "HTTP/1.1";
}
