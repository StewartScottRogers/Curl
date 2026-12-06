using System.Net;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Opens a tunnel through a SOCKS proxy: runs the SOCKS4, SOCKS4a, SOCKS5 or SOCKS5h
/// handshake curl 8.21.0 runs (measured; the commands and bytes are in BL-213's Notes).
/// </summary>
/// <remarks>
/// Every read takes exactly the bytes the reply's layout says it holds, so no byte after
/// the handshake is taken off the connection: whatever follows belongs to the tunnel.
/// </remarks>
internal static class SocksProxyTunnel
{
    /// <summary>
    /// The exit 97 message when the proxy closes the connection before a reply is complete.
    /// </summary>
    public const string ProxyClosedMessage = "Failed to receive SOCKS response, proxy closed connection";

    /// <summary>
    /// Runs the handshake for <paramref name="proxy" />'s kind, asking the proxy to connect
    /// to <paramref name="host" /> and <paramref name="port" />.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="proxy">The proxy, whose kind picks the handshake and whose credential is presented.</param>
    /// <param name="host">The host the tunnel reaches, without brackets around an IPv6 literal.</param>
    /// <param name="port">The port the tunnel reaches.</param>
    /// <param name="resolve">Resolves <paramref name="host" /> when the kind resolves it locally (SOCKS4 and SOCKS5).</param>
    /// <param name="socks5Authentication">The methods a SOCKS5 greeting offers, and how GSS-API runs (BL-615).</param>
    /// <param name="events">Receives the <c>-v</c> lines a failed SOCKS5 GSS-API negotiation prints (BL-1039).</param>
    /// <param name="trace">
    /// Receives curl 8.21.0's <c>[SOCKS]</c> lines as the handshake runs, under <c>--trace-config
    /// socks</c>, <c>proxy</c> or <c>all</c> (BL-1191); <see langword="null" /> writes none.
    /// </param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>
    /// <see langword="null" /> when the tunnel is open; else the failure, exit 97
    /// (<see cref="CurlExitCode.Proxy" />) with curl's message, or exit 6 (43 for bad <c>--dns-servers</c> options) when the host does
    /// not resolve.
    /// </returns>
    public static async ValueTask<ConnectResult?> OpenAsync(
        IConnection connection,
        ProxyEndpoint proxy,
        string host,
        int port,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        Socks5AuthenticationOptions socks5Authentication,
        ITransferEvents events,
        ITransferEvents? trace,
        CancellationToken cancellationToken)
    {
        try
        {
            return await (proxy.Kind is ProxyKind.Socks4 or ProxyKind.Socks4a
                ? Socks4Handshake.RunAsync(connection, proxy, host, port, resolve, trace, cancellationToken)
                : Socks5Handshake.RunAsync(connection, proxy, host, port, resolve, socks5Authentication, events, trace, cancellationToken)).ConfigureAwait(false);
        }
        catch (SocksSendFailedException failure)
        {
            // A socket error while writing a request is curl's own send message for that step (BL-5423).
            return Failed(failure.ProxyError, failure.Message);
        }
        catch (IOException failure) when (CurlSocketErrorText.ReceiveFailure(failure) is { } receiveFailure)
        {
            // A socket error while reading a reply (a reset) is curl's exit 97 "Recv failure: ..." (BL-5382).
            return Failed(CurlProxyCode.ReceiveConnect, receiveFailure);
        }
    }

    /// <summary>
    /// Runs the SOCKS5 or SOCKS5h handshake for a UDP relay (<see cref="Socks5Handshake.AssociateUdpAsync" />), with
    /// curl's exit 97 for a request it could not send or a reply it could not read, as <see cref="OpenAsync" /> gives them.
    /// </summary>
    /// <param name="connection">The control connection to the proxy.</param>
    /// <param name="proxy">The SOCKS5 or SOCKS5h proxy.</param>
    /// <param name="host">The host the datagrams go to, without brackets around an IPv6 literal.</param>
    /// <param name="port">The port the datagrams go to.</param>
    /// <param name="resolve">Resolves <paramref name="host" /> for SOCKS5, and a relay named by host name.</param>
    /// <param name="socks5Authentication">The methods the greeting offers, and how GSS-API runs.</param>
    /// <param name="events">Receives the <c>-v</c> lines a failure prints.</param>
    /// <param name="trace">Receives the <c>[SOCKS]</c> lines, or <see langword="null" /> for none.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The association, or the failure.</returns>
    public static async ValueTask<(Socks5UdpAssociation? Association, ConnectResult? Failure)> AssociateUdpAsync(
        IConnection connection,
        ProxyEndpoint proxy,
        string host,
        int port,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        Socks5AuthenticationOptions socks5Authentication,
        ITransferEvents events,
        ITransferEvents? trace,
        CancellationToken cancellationToken)
    {
        try
        {
            return await Socks5Handshake.AssociateUdpAsync(connection, proxy, host, port, resolve, socks5Authentication, events, trace, cancellationToken).ConfigureAwait(false);
        }
        catch (SocksSendFailedException failure)
        {
            return (null, Failed(failure.ProxyError, failure.Message));
        }
        catch (IOException failure) when (CurlSocketErrorText.ReceiveFailure(failure) is { } receiveFailure)
        {
            return (null, Failed(CurlProxyCode.ReceiveConnect, receiveFailure));
        }
    }

    /// <summary>
    /// Writes <c>[SOCKS] </c> and <paramref name="line" /> to <paramref name="trace" />, when there is one.
    /// </summary>
    /// <param name="trace">Receives the line, or <see langword="null" /> when the lines are off.</param>
    /// <param name="line">The line, without its <c>[SOCKS] </c> prefix.</param>
    public static void Trace(ITransferEvents? trace, string line) => trace?.ReportInfo("[SOCKS] " + line);

    /// <summary>
    /// Reads exactly <paramref name="buffer" />'s length from the connection.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="buffer">Filled with the bytes read.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns><see langword="true" /> when the buffer was filled; <see langword="false" /> when the proxy closed first.</returns>
    public static async ValueTask<bool> ReadExactlyAsync(IConnection connection, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        var filled = 0;
        while (filled < buffer.Length)
        {
            var read = await connection.ReadAsync(buffer[filled..], cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return false;
            }

            filled += read;
        }

        return true;
    }

    /// <summary>
    /// Reads a reply of exactly <paramref name="length" /> bytes from the connection.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="length">The number of bytes the reply holds.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The reply, or <see langword="null" /> when the proxy closed first.</returns>
    public static async ValueTask<byte[]?> ReadReplyAsync(IConnection connection, int length, CancellationToken cancellationToken)
    {
        var reply = new byte[length];
        return await ReadExactlyAsync(connection, reply, cancellationToken).ConfigureAwait(false) ? reply : null;
    }

    /// <summary>
    /// Writes <paramref name="bytes" /> to the proxy and flushes them.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="bytes">The handshake message.</param>
    /// <param name="sendFailureCode">The <c>CURLPX_SEND_*</c> code curl reports when this step's write fails (BL-5423).</param>
    /// <param name="sendFailureMessage">The message curl reports when this step's write fails.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes once the bytes are flushed.</returns>
    public static async ValueTask SendAsync(
        IConnection connection,
        byte[] bytes,
        CurlProxyCode sendFailureCode,
        string sendFailureMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            await connection.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException failure) when (CurlSocketErrorText.SendFailure(failure) is not null)
        {
            throw new SocksSendFailedException(sendFailureCode, sendFailureMessage, failure);
        }
    }

    /// <summary>Carries a failed handshake write from <see cref="SendAsync" /> to <see cref="OpenAsync" />.</summary>
    /// <param name="proxyError">The <c>CURLPX_SEND_*</c> code of the step.</param>
    /// <param name="message">curl's message for the step.</param>
    /// <param name="inner">The socket failure.</param>
    private sealed class SocksSendFailedException(CurlProxyCode proxyError, string message, IOException inner)
        : Exception(message, inner)
    {
        public CurlProxyCode ProxyError { get; } = proxyError;
    }

    /// <summary>
    /// Parses <paramref name="host" /> as an IP address literal written the way it prints,
    /// as curl tells a literal from a name to resolve.
    /// </summary>
    /// <param name="host">The host, without brackets.</param>
    /// <returns>The address, or <see langword="null" /> when the host is a name.</returns>
    public static IPAddress? ParseAddressLiteral(string host) =>
        IPAddress.TryParse(host, out var address)
            && (address.AddressFamily == AddressFamily.InterNetworkV6 || address.ToString() == host)
            ? address
            : null;

    /// <summary>
    /// Creates the exit 97 failure with <paramref name="message" /> and the <c>CURLPX_*</c> code
    /// curl gives it (BL-2375).
    /// </summary>
    /// <param name="proxyError">Why the handshake failed, as <c>CURLINFO_PROXY_ERROR</c> reports it.</param>
    /// <param name="message">curl's message.</param>
    /// <returns>A failed <see cref="ConnectResult" />.</returns>
    public static ConnectResult? Failed(CurlProxyCode proxyError, string message) =>
        ConnectResult.Failed(CurlExitCode.Proxy, message, null, proxyError: proxyError);

    /// <summary>
    /// Creates the failure for a host that does not resolve: exit 6 with the resolver's reason
    /// when it gave one, or exit 43 when the <c>--dns-servers</c> options did not parse, as a
    /// direct connect reports it (<see cref="NameResolutionFailure" />, measured on curl 8.22.0
    /// with c-ares 1.34.8, BL-829).
    /// </summary>
    /// <param name="host">The host.</param>
    /// <param name="port">The port the host was resolved for.</param>
    /// <param name="failure">Why, as the resolver reported it; <see cref="DnsLookupFailure.None" /> when it did not say.</param>
    /// <returns>A failed <see cref="ConnectResult" />.</returns>
    public static ConnectResult? CouldNotResolve(string host, int port, DnsLookupFailure failure)
    {
        var (exitCode, message) = NameResolutionFailure.Describe(CurlExitCode.CouldntResolveHost, "host", host, port, failure);
        return ConnectResult.Failed(exitCode, message);
    }
}
