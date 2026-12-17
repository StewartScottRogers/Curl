using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The SOCKS4 and SOCKS4a handshake as curl 8.21.0 runs it (measured): one CONNECT request
/// of <c>04 01</c>, the port, the IPv4 address, the user ID and a zero byte, then SOCKS4a's
/// host name and a zero byte; one eight-byte reply.
/// </summary>
/// <remarks>
/// SOCKS4 resolves the host locally and sends its first IPv4 address. SOCKS4a sends
/// <c>0.0.0.1</c> and the host as written, an address literal included, for the proxy to
/// resolve. The user ID is the credential's user name; the password is never sent.
/// </remarks>
internal static class Socks4Handshake
{
    /// <summary>The most bytes a SOCKS4 user ID may hold (measured: 256 is refused).</summary>
    public const int MaximumUserIdBytes = 255;

    /// <summary>The most bytes a SOCKS4a host name may hold (measured: 255 is refused).</summary>
    public const int MaximumHostBytes = 254;

    private const byte RequestGranted = 0x5A;

    /// <summary>
    /// Runs the handshake.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="proxy">The SOCKS4 or SOCKS4a proxy.</param>
    /// <param name="host">The host the tunnel reaches.</param>
    /// <param name="port">The port the tunnel reaches.</param>
    /// <param name="resolve">Resolves the host for SOCKS4.</param>
    /// <param name="trace">Receives the <c>[SOCKS]</c> lines, or <see langword="null" /> for none.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns><see langword="null" /> when the tunnel is open, else the failure.</returns>
    public static async ValueTask<ConnectResult?> RunAsync(
        IConnection connection,
        ProxyEndpoint proxy,
        string host,
        int port,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        ITransferEvents? trace,
        CancellationToken cancellationToken)
    {
        var kind = TraceConnecting(proxy, host, port, trace);
        var userId = Encoding.UTF8.GetBytes(proxy.Credential?.UserName ?? string.Empty);
        if (userId.Length > MaximumUserIdBytes)
        {
            return SocksProxyTunnel.Failed(CurlProxyCode.LongUser, "Too long SOCKS proxy username");
        }

        var (destination, failure) = proxy.Kind == ProxyKind.Socks4a
            ? RemotelyResolvedDestination(host)
            : await LocallyResolvedDestinationAsync(host, port, resolve, cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            return failure;
        }

        return await RequestAsync(connection, kind, BuildRequest(port, destination, userId), destination, trace, cancellationToken).ConfigureAwait(false);
    }

    // curl 8.21.0 names the kind and the destination as given before anything else (BL-1191 Notes).
    // Returns the kind's name, SOCKS4 or SOCKS4a, for the granted line.
    private static string TraceConnecting(ProxyEndpoint proxy, string host, int port, ITransferEvents? trace)
    {
        var kind = proxy.Kind == ProxyKind.Socks4a ? "SOCKS4a" : "SOCKS4";
        SocksProxyTunnel.Trace(trace, string.Create(CultureInfo.InvariantCulture, $"{kind} connecting to {host}:{port}"));
        return kind;
    }

    // Sends the request and checks the proxy's eight-byte reply, writing the [SOCKS] lines around them.
    private static async ValueTask<ConnectResult?> RequestAsync(
        IConnection connection,
        string kind,
        byte[] request,
        Socks4Destination destination,
        ITransferEvents? trace,
        CancellationToken cancellationToken)
    {
        if (destination.HostName is null)
        {
            SocksProxyTunnel.Trace(trace, $"SOCKS4 connect to IPv4 {new IPAddress(destination.Address)} (locally resolved)");
        }

        var result = await ExchangeAsync(connection, request, trace, cancellationToken).ConfigureAwait(false);
        if (result is null)
        {
            SocksProxyTunnel.Trace(trace, $"{kind} request granted.");
        }

        return result;
    }

    private static async ValueTask<ConnectResult?> ExchangeAsync(IConnection connection, byte[] request, ITransferEvents? trace, CancellationToken cancellationToken)
    {
        await SocksProxyTunnel.SendAsync(connection, request, CurlProxyCode.SendConnect, "Failed to send SOCKS4 connect request.", cancellationToken).ConfigureAwait(false);
        SocksProxyTunnel.Trace(trace, "adjust pollset in (4)");
        var reply = new byte[8];
        return await SocksProxyTunnel.ReadExactlyAsync(connection, reply, cancellationToken).ConfigureAwait(false)
            ? CheckReply(reply)
            : SocksProxyTunnel.Failed(CurlProxyCode.Closed, SocksProxyTunnel.ProxyClosedMessage);
    }

    // SOCKS4a names the host after the user ID and asks for 0.0.0.1, which tells the proxy to resolve it.
    private static (Socks4Destination Destination, ConnectResult? Failure) RemotelyResolvedDestination(string host)
    {
        var hostBytes = Encoding.UTF8.GetBytes(host);
        return hostBytes.Length > MaximumHostBytes
            ? (default, SocksProxyTunnel.Failed(CurlProxyCode.LongHostname, "SOCKS4: too long hostname"))
            : (new Socks4Destination([0, 0, 0, 1], hostBytes), null);
    }

    private static async ValueTask<(Socks4Destination Destination, ConnectResult? Failure)> LocallyResolvedDestinationAsync(
        string host,
        int port,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        CancellationToken cancellationToken)
    {
        var literal = SocksProxyTunnel.ParseAddressLiteral(host);
        var (addresses, failure) = literal is not null
            ? new DnsResolution([literal], DnsLookupFailure.None)
            : await resolve(host, port, cancellationToken).ConfigureAwait(false);
        var ipv4 = addresses.FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork);
        if (ipv4 is not null)
        {
            return (new Socks4Destination(ipv4.GetAddressBytes(), null), null);
        }

        // A named host with no IPv4 address is unresolved to curl; only an IPv6 literal is named as unsupported.
        return literal is not null
            ? (default, SocksProxyTunnel.Failed(CurlProxyCode.ResolveHost, $"SOCKS4 connection to {literal} not supported"))
            : (default, SocksProxyTunnel.CouldNotResolve(host, port, failure));
    }

    private static byte[] BuildRequest(int port, Socks4Destination destination, byte[] userId)
    {
        var portBytes = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(portBytes, (ushort)port);
        var request = new List<byte> { 4, 1 };
        request.AddRange(portBytes);
        request.AddRange(destination.Address);
        request.AddRange(userId);
        request.Add(0);
        if (destination.HostName is { } hostName)
        {
            request.AddRange(hostName);
            request.Add(0);
        }

        return [.. request];
    }

    private static ConnectResult? CheckReply(byte[] reply)
    {
        if (reply[0] != 0)
        {
            return SocksProxyTunnel.Failed(CurlProxyCode.BadVersion, "SOCKS4 reply has wrong version, version should be 0.");
        }

        if (reply[1] == RequestGranted)
        {
            return null;
        }

        // The address and port are the reply's own, as curl prints them.
        var boundPort = BinaryPrimitives.ReadUInt16BigEndian(reply.AsSpan(2));
        return SocksProxyTunnel.Failed(RejectionProxyError(reply[1]), string.Create(
            CultureInfo.InvariantCulture,
            $"[SOCKS] cannot complete SOCKS4 connection to {reply[4]}.{reply[5]}.{reply[6]}.{reply[7]}:{boundPort}. ({reply[1]}), {RejectionReason(reply[1])}"));
    }

    private static string RejectionReason(byte code) => code switch
    {
        0x5B => "request rejected or failed.",
        0x5C => "request rejected because SOCKS server cannot connect to identd on the client.",
        0x5D => "request rejected because the client program and identd report different user-ids.",
        _ => "Unknown.",
    };

    // The CURLPX code upstream's socks.c gives each rejection.
    private static CurlProxyCode RejectionProxyError(byte code) => code switch
    {
        0x5B => CurlProxyCode.RequestFailed,
        0x5C => CurlProxyCode.Identd,
        0x5D => CurlProxyCode.IdentdDiffer,
        _ => CurlProxyCode.UnknownFail,
    };

    // The four address bytes of the request, and SOCKS4a's host name or null.
    private readonly record struct Socks4Destination(byte[] Address, byte[]? HostName);
}
