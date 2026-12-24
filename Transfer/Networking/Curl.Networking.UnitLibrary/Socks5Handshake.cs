using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The SOCKS5 and SOCKS5h handshake (RFC 1928, with RFC 1929 user name and password) as
/// curl 8.21.0 runs it (measured): a greeting offering no authentication, GSSAPI unless
/// <c>--socks5-basic</c> alone was given, and user name and password when there is a credential
/// unless <c>--socks5-gssapi</c> alone was given; RFC 1929's sub-negotiation or RFC 1961's GSS-API
/// exchange (<see cref="Socks5GssapiNegotiation" />) when the proxy picks it; then one CONNECT
/// request and its reply.
/// </summary>
/// <remarks>
/// SOCKS5 resolves the host locally and sends its first address; SOCKS5h sends the host
/// name for the proxy to resolve. Both send an address literal as an address. A proxy that
/// picks a method that was not allowed fails with curl's message for it. ADR-0084 and
/// ADR-0276 record these choices.
/// </remarks>
internal static class Socks5Handshake
{
    /// <summary>The most bytes a SOCKS5h host name may hold (measured: 256 is refused).</summary>
    public const int MaximumHostBytes = 255;

    /// <summary>The most bytes the user name or the password may hold (measured: 256 is refused).</summary>
    public const int MaximumCredentialBytes = 255;

    private const byte NoAuthentication = 0;
    private const byte Gssapi = 1;
    private const byte UserNameAndPassword = 2;
    private const byte NoAcceptableMethod = 0xFF;

    /// <summary>
    /// Runs the handshake.
    /// </summary>
    /// <param name="connection">The connection to the proxy.</param>
    /// <param name="proxy">The SOCKS5 or SOCKS5h proxy.</param>
    /// <param name="host">The host the tunnel reaches.</param>
    /// <param name="port">The port the tunnel reaches.</param>
    /// <param name="resolve">Resolves the host for SOCKS5.</param>
    /// <param name="authentication">The methods allowed, and how GSS-API runs.</param>
    /// <param name="events">Receives the <c>-v</c> lines a failed GSS-API negotiation prints.</param>
    /// <param name="trace">Receives the <c>[SOCKS]</c> lines, or <see langword="null" /> for none.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns><see langword="null" /> when the tunnel is open, else the failure.</returns>
    public static async ValueTask<ConnectResult?> RunAsync(
        IConnection connection,
        ProxyEndpoint proxy,
        string host,
        int port,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        Socks5AuthenticationOptions authentication,
        ITransferEvents events,
        ITransferEvents? trace,
        CancellationToken cancellationToken)
    {
        // curl 8.21.0 names the destination as given before anything else (BL-1191 Notes).
        SocksProxyTunnel.Trace(trace, string.Create(CultureInfo.InvariantCulture, $"SOCKS5: connecting to {host}:{port}"));
        if (DestinationOf(proxy, host, port) is not { } destination)
        {
            return EchoFailure(HostNameTooLong(), events);
        }

        var unreadableReply = new StrongBox<string?>();
        byte[] address = [];
        var failure = await AuthenticateThenRequestAsync(
            connection,
            proxy,
            authentication,
            events,
            trace,
            async () =>
            {
                (address, var resolveFailure) = await AddressFieldOfAsync(destination, resolve, cancellationToken).ConfigureAwait(false);
                return resolveFailure;
            },
            () => RequestConnectAsync(connection, destination, address, unreadableReply, trace, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        if (unreadableReply.Value is { } followingLine)
        {
            events.ReportInfo(followingLine);
        }

        return failure;
    }

    /// <summary>
    /// Runs the handshake for a UDP relay (RFC 1928 sections 4, 6 and 7): the same greeting and authentication as
    /// <see cref="RunAsync" />, then a <c>UDP ASSOCIATE</c> request from address and port all zeros, as a client that
    /// does not yet know them sends it, and its reply, whose bound address is the relay every datagram goes to.
    /// </summary>
    /// <remarks>
    /// The destination's address goes in each datagram's header (<see cref="Socks5UdpAssociation.DatagramHeader" />):
    /// SOCKS5 resolves the host locally and sends its first address, SOCKS5h sends the host name (address type 3) for the
    /// proxy to resolve; both send an address literal as an address. A relay the proxy names by host name is resolved
    /// with <paramref name="resolve" />.
    /// </remarks>
    /// <param name="connection">The control connection to the proxy, which the association lives as long as.</param>
    /// <param name="proxy">The SOCKS5 or SOCKS5h proxy.</param>
    /// <param name="host">The host the datagrams go to.</param>
    /// <param name="port">The port the datagrams go to.</param>
    /// <param name="resolve">Resolves the host for SOCKS5, and a relay named by host name.</param>
    /// <param name="authentication">The methods allowed, and how GSS-API runs.</param>
    /// <param name="events">Receives the <c>-v</c> lines a failure prints.</param>
    /// <param name="trace">Receives the <c>[SOCKS]</c> lines, or <see langword="null" /> for none.</param>
    /// <param name="cancellationToken">Cancels the handshake.</param>
    /// <returns>The association once the proxy granted it, else the failure.</returns>
    public static async ValueTask<(Socks5UdpAssociation? Association, ConnectResult? Failure)> AssociateUdpAsync(
        IConnection connection,
        ProxyEndpoint proxy,
        string host,
        int port,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        Socks5AuthenticationOptions authentication,
        ITransferEvents events,
        ITransferEvents? trace,
        CancellationToken cancellationToken)
    {
        SocksProxyTunnel.Trace(trace, string.Create(CultureInfo.InvariantCulture, $"SOCKS5: UDP ASSOCIATE for {host}:{port}"));
        if (DestinationOf(proxy, host, port) is not { } destination)
        {
            return (null, EchoFailure(HostNameTooLong(), events));
        }

        Socks5UdpAssociation? association = null;
        var failure = await AuthenticateThenRequestAsync(
            connection,
            proxy,
            authentication,
            events,
            trace,
            static () => ValueTask.FromResult<ConnectResult?>(null),
            async () =>
            {
                (association, var requestFailure) = await RequestUdpAssociateAsync(connection, destination, resolve, trace, cancellationToken).ConfigureAwait(false);
                return requestFailure;
            },
            cancellationToken).ConfigureAwait(false);
        return (association, failure);
    }

    // The greeting and authentication, then the request once they succeed; a failure is echoed as a -v line unless
    // a failed GSS-API exchange already wrote its own. A failure from afterGreeting ends the handshake before the
    // proxy's answer is read: curl 8.24.0 looks a SOCKS5 destination up once its greeting is on the wire and ends
    // with exit 6 without waiting for the proxy (measured, BL-7272).
    private static async ValueTask<ConnectResult?> AuthenticateThenRequestAsync(
        IConnection connection,
        ProxyEndpoint proxy,
        Socks5AuthenticationOptions authentication,
        ITransferEvents events,
        ITransferEvents? trace,
        Func<ValueTask<ConnectResult?>> afterGreeting,
        Func<ValueTask<ConnectResult?>> request,
        CancellationToken cancellationToken)
    {
        var gssapiEchoed = new StrongBox<bool>();
        await SendGreetingAsync(connection, proxy, authentication, cancellationToken).ConfigureAwait(false);
        var failure = await afterGreeting().ConfigureAwait(false)
            ?? await NegotiateAuthenticationAsync(connection, proxy, authentication, events, trace, gssapiEchoed, cancellationToken).ConfigureAwait(false)
            ?? await request().ConfigureAwait(false);
        return gssapiEchoed.Value ? failure : EchoFailure(failure, events);
    }

    // The destination as the proxy's kind sends it, or null when SOCKS5h would send a host name longer than 255 bytes.
    private static Socks5Destination? DestinationOf(ProxyEndpoint proxy, string host, int port)
    {
        var literal = SocksProxyTunnel.ParseAddressLiteral(host);
        var hostName = proxy.Kind == ProxyKind.Socks5Hostname && literal is null ? Encoding.UTF8.GetBytes(host) : null;
        return hostName?.Length > MaximumHostBytes
            ? null
            : new Socks5Destination(host, port, hostName, literal, proxy.Kind == ProxyKind.Socks5Hostname);
    }

    private static ConnectResult? HostNameTooLong() =>
        SocksProxyTunnel.Failed(CurlProxyCode.LongHostname, "SOCKS5: the destination hostname is too long to be resolved remotely by the proxy.");

    // curl 8.22.0's failf also writes the message as a -v line (measured, BL-3950); a failed
    // GSS-API exchange has already written its own lines. A destination that did not resolve (exit 6)
    // writes none here: the resolve itself writes curl's lines (measured, BL-6161).
    private static ConnectResult? EchoFailure(ConnectResult? failure, ITransferEvents events)
    {
        if (failure is not null && failure.ExitCode != CurlExitCode.CouldntResolveHost)
        {
            events.ReportInfo(failure.ErrorMessage!);
        }

        return failure;
    }

    private static async ValueTask<ConnectResult?> NegotiateGssapiAsync(
        IConnection connection,
        ProxyEndpoint proxy,
        Socks5AuthenticationOptions authentication,
        ITransferEvents events,
        StrongBox<bool> gssapiEchoed,
        CancellationToken cancellationToken)
    {
        var failure = await Socks5GssapiNegotiation.RunAsync(connection, proxy.Host, authentication, events, cancellationToken).ConfigureAwait(false);
        gssapiEchoed.Value = failure is not null;
        return failure;
    }

    private static async ValueTask<ConnectResult?> NegotiateAuthenticationAsync(
        IConnection connection,
        ProxyEndpoint proxy,
        Socks5AuthenticationOptions authentication,
        ITransferEvents events,
        ITransferEvents? trace,
        StrongBox<bool> gssapiEchoed,
        CancellationToken cancellationToken)
    {
        var credential = OfferedCredential(proxy, authentication);
        SocksProxyTunnel.Trace(trace, "adjust pollset in (7)");

        return await SocksProxyTunnel.ReadReplyAsync(connection, 2, cancellationToken).ConfigureAwait(false) switch
        {
            null => SocksProxyTunnel.Failed(CurlProxyCode.Closed, SocksProxyTunnel.ProxyClosedMessage),
            [not 5, _] => SocksProxyTunnel.Failed(CurlProxyCode.BadVersion, "Received invalid version in initial SOCKS5 response."),
            [_, NoAuthentication] => authentication.RequiresAuthentication ? SocksProxyTunnel.Failed(CurlProxyCode.NoAuthentication, "The SOCKS5 proxy selected no authentication, which is not accepted.") : null,
            [_, UserNameAndPassword] when !authentication.AllowUserNameAndPassword =>
                SocksProxyTunnel.Failed(CurlProxyCode.NoAuthentication, "BASIC authentication proposed but not enabled."),
            [_, UserNameAndPassword] => await AuthenticateAsync(connection, credential, cancellationToken).ConfigureAwait(false),
            [_, Gssapi] when !authentication.AllowGssapi =>
                SocksProxyTunnel.Failed(CurlProxyCode.GssapiPerMessage, "SOCKS5 GSSAPI per-message authentication is not enabled."),
            [_, Gssapi] => await NegotiateGssapiAsync(connection, proxy, authentication, events, gssapiEchoed, cancellationToken).ConfigureAwait(false),
            [_, NoAcceptableMethod] => SocksProxyTunnel.Failed(CurlProxyCode.NoAuthentication, "No authentication method was acceptable."),
            _ => SocksProxyTunnel.Failed(CurlProxyCode.UnknownMode, "Unknown SOCKS5 mode attempted to be used by server."),
        };
    }

    // Without user name and password allowed, curl forgets the credential (measured).
    private static NetworkCredential? OfferedCredential(ProxyEndpoint proxy, Socks5AuthenticationOptions authentication) =>
        authentication.AllowUserNameAndPassword ? proxy.Credential : null;

    private static ValueTask SendGreetingAsync(IConnection connection, ProxyEndpoint proxy, Socks5AuthenticationOptions authentication, CancellationToken cancellationToken) =>
        SocksProxyTunnel.SendAsync(
            connection,
            Greeting(authentication.AllowGssapi, OfferedCredential(proxy, authentication) is not null, !authentication.RequiresAuthentication),
            CurlProxyCode.SendRequest,
            "Unable to send initial SOCKS5 request.",
            cancellationToken);

    // Version 5, the method count, then no authentication, GSSAPI and user name and password
    // as allowed, in that order (measured).
    private static byte[] Greeting(bool offerGssapi, bool offerUserNameAndPassword, bool offerNoAuthentication)
    {
        List<byte> methods = offerNoAuthentication ? [NoAuthentication] : [];
        if (offerGssapi)
        {
            methods.Add(Gssapi);
        }

        if (offerUserNameAndPassword)
        {
            methods.Add(UserNameAndPassword);
        }

        return [5, (byte)methods.Count, .. methods];
    }

    // RFC 1929.
    private static async ValueTask<ConnectResult?> AuthenticateAsync(
        IConnection connection,
        NetworkCredential? credential,
        CancellationToken cancellationToken)
    {
        var (request, failure) = BuildAuthenticationRequest(credential);
        if (failure is not null)
        {
            return failure;
        }

        await SocksProxyTunnel.SendAsync(connection, request, CurlProxyCode.SendAuthentication, "Failed to send SOCKS5 sub-negotiation request.", cancellationToken).ConfigureAwait(false);
        return await SocksProxyTunnel.ReadReplyAsync(connection, 2, cancellationToken).ConfigureAwait(false) switch
        {
            null => SocksProxyTunnel.Failed(CurlProxyCode.Closed, SocksProxyTunnel.ProxyClosedMessage),
            [_, 0] => null,
            { } status => SocksProxyTunnel.Failed(CurlProxyCode.UserRejected, $"User was rejected by the SOCKS5 server ({status[0]} {status[1]})."),
        };
    }

    // With no credential curl still answers, with an empty user name and password (measured).
    private static (byte[] Request, ConnectResult? Failure) BuildAuthenticationRequest(NetworkCredential? credential)
    {
        var userName = EncodeUtf8(credential?.UserName);
        var password = EncodeUtf8(credential?.Password);
        if (userName.Length > MaximumCredentialBytes)
        {
            return ([], SocksProxyTunnel.Failed(CurlProxyCode.LongUser, "Excessive username length for proxy auth"));
        }

        return password.Length > MaximumCredentialBytes
            ? ([], SocksProxyTunnel.Failed(CurlProxyCode.LongPassword, "Excessive password length for proxy auth"))
            : (FormatAuthenticationRequest(userName, password), null);
    }

    private static byte[] EncodeUtf8(string? text) => Encoding.UTF8.GetBytes(text ?? string.Empty);

    private static byte[] FormatAuthenticationRequest(byte[] userName, byte[] password) =>
        [1, (byte)userName.Length, .. userName, (byte)password.Length, .. password];

    private static async ValueTask<ConnectResult?> RequestConnectAsync(
        IConnection connection,
        Socks5Destination destination,
        byte[] address,
        StrongBox<string?> unreadableReply,
        ITransferEvents? trace,
        CancellationToken cancellationToken)
    {
        var (host, port) = (destination.Host, destination.Port);

        // SOCKS5h names the host as given, an address literal too; SOCKS5 the address it sends,
        // an IPv6 one in brackets (measured, BL-1191 Notes).
        SocksProxyTunnel.Trace(trace, destination.ResolvedRemotely
            ? string.Create(CultureInfo.InvariantCulture, $"SOCKS5 connect to {host}:{port} (remotely resolved)")
            : string.Create(CultureInfo.InvariantCulture, $"SOCKS5 connect to {PrintableAddress(address)}:{port} (locally resolved)"));
        byte[] request = [5, 1, 0, .. address, .. PortBytes(port)];
        await SocksProxyTunnel.SendAsync(connection, request, CurlProxyCode.SendConnect, "Failed to send SOCKS5 connect request.", cancellationToken).ConfigureAwait(false);
        SocksProxyTunnel.Trace(trace, "adjust pollset in (15)");
        var result = await ReadConnectReplyAsync(connection, host, unreadableReply, cancellationToken).ConfigureAwait(false);
        if (result is null)
        {
            SocksProxyTunnel.Trace(trace, "SOCKS5 request granted.");
        }

        return result;
    }

    // The address type and address of the destination: its host name for SOCKS5h (type 3), else its address.
    private static async ValueTask<(byte[] Address, ConnectResult? Failure)> AddressFieldOfAsync(
        Socks5Destination destination,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        CancellationToken cancellationToken) =>
        destination.HostName is { } hostName
            ? ([3, (byte)hostName.Length, .. hostName], null)
            : await ResolveAddressAsync(destination.Host, destination.Port, destination.Literal, resolve, cancellationToken).ConfigureAwait(false);

    private static async ValueTask<(Socks5UdpAssociation? Association, ConnectResult? Failure)> RequestUdpAssociateAsync(
        IConnection connection,
        Socks5Destination destination,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        ITransferEvents? trace,
        CancellationToken cancellationToken)
    {
        var (address, failure) = await AddressFieldOfAsync(destination, resolve, cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            return (null, failure);
        }

        // RFC 1928 section 6: the address and port the client sends from, all zeros when it does not know them yet.
        byte[] request = [5, 3, 0, 1, 0, 0, 0, 0, 0, 0];
        await SocksProxyTunnel.SendAsync(connection, request, CurlProxyCode.SendConnect, "Failed to send SOCKS5 UDP ASSOCIATE request.", cancellationToken).ConfigureAwait(false);
        var (relay, replyFailure) = await ReadUdpAssociateReplyAsync(connection, destination.Host, resolve, cancellationToken).ConfigureAwait(false);
        if (relay is null)
        {
            return (null, replyFailure);
        }

        SocksProxyTunnel.Trace(trace, string.Create(CultureInfo.InvariantCulture, $"SOCKS5 UDP ASSOCIATE granted, relay {relay}"));
        var port = destination.Port;
        return (new Socks5UdpAssociation([0, 0, 0, .. address, .. PortBytes(port)], relay), null);
    }

    // The reply to UDP ASSOCIATE, checked as a CONNECT reply is: the relay its bound address and port name, or the failure.
    private static async ValueTask<(IPEndPoint? Relay, ConnectResult? Failure)> ReadUdpAssociateReplyAsync(
        IConnection connection,
        string host,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        CancellationToken cancellationToken)
    {
        if (await SocksProxyTunnel.ReadReplyAsync(connection, 5, cancellationToken).ConfigureAwait(false) is not { } header)
        {
            return (null, SocksProxyTunnel.Failed(CurlProxyCode.Closed, SocksProxyTunnel.ProxyClosedMessage));
        }

        var (remainingBytes, failure) = CheckConnectReplyHeader(header, host);
        if (failure is not null)
        {
            return (null, failure);
        }

        return await SocksProxyTunnel.ReadReplyAsync(connection, remainingBytes, cancellationToken).ConfigureAwait(false) is { } rest
            ? await RelayOfAsync(header, rest, resolve, cancellationToken).ConfigureAwait(false)
            : (null, SocksProxyTunnel.Failed(CurlProxyCode.Closed, SocksProxyTunnel.ProxyClosedMessage));
    }

    // The relay a UDP ASSOCIATE reply names: its IPv4 or IPv6 address, or its host name resolved; then the two-byte port.
    private static byte[] PortBytes(int port)
    {
        var portBytes = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(portBytes, (ushort)port);
        return portBytes;
    }

    private static async ValueTask<(IPEndPoint? Relay, ConnectResult? Failure)> RelayOfAsync(
        byte[] header,
        byte[] rest,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        CancellationToken cancellationToken)
    {
        var port = BinaryPrimitives.ReadUInt16BigEndian(rest.AsSpan(rest.Length - 2));
        if (header[3] != 3)
        {
            return (new IPEndPoint(new IPAddress([header[4], .. rest.AsSpan(0, rest.Length - 2)]), port), null);
        }

        var name = Encoding.ASCII.GetString(rest, 0, rest.Length - 2);
        var (addresses, failure) = await resolve(name, port, cancellationToken).ConfigureAwait(false);
        return addresses.Count == 0
            ? (null, SocksProxyTunnel.CouldNotResolve(name, port, failure))
            : (new IPEndPoint(addresses[0], port), null);
    }

    // The address field of a request whose address type is IPv4 (1) or IPv6 (4), as curl prints it.
    private static string PrintableAddress(byte[] address)
    {
        var printed = new IPAddress(address.AsSpan(1)).ToString();
        return address[0] == 4 ? $"[{printed}]" : printed;
    }

    private static async ValueTask<(byte[] Address, ConnectResult? Failure)> ResolveAddressAsync(
        string host,
        int port,
        IPAddress? literal,
        Func<string, int, CancellationToken, ValueTask<DnsResolution>> resolve,
        CancellationToken cancellationToken)
    {
        var (addresses, failure) = literal is not null
            ? new DnsResolution([literal], DnsLookupFailure.None)
            : await resolve(host, port, cancellationToken).ConfigureAwait(false);
        if (addresses.Count == 0)
        {
            return ([], SocksProxyTunnel.CouldNotResolve(host, port, failure));
        }

        var address = addresses[0];
        var addressType = address.AddressFamily == AddressFamily.InterNetworkV6 ? (byte)4 : (byte)1;
        return ([addressType, .. address.GetAddressBytes()], null);
    }

    // The host and port the tunnel reaches; HostName is the name SOCKS5h sends, or null to send
    // the host's address; ResolvedRemotely is whether the proxy is SOCKS5h.
    private readonly record struct Socks5Destination(string Host, int Port, byte[]? HostName, IPAddress? Literal, bool ResolvedRemotely);

    // curl reads ten bytes, an IPv4 reply's length, before it looks at any of them (STD-562).
    private const int ConnectReplyFirstRead = 10;

    // The reply is the version, the status, a reserved byte and the bound address, whose
    // length its type gives; all of it is read so the tunnel starts at the next byte. A reply that
    // is cut short or cannot be read is followed by curl's "cannot complete" line.
    private static async ValueTask<ConnectResult?> ReadConnectReplyAsync(IConnection connection, string host, StrongBox<string?> unreadableReply, CancellationToken cancellationToken)
    {
        if (await SocksProxyTunnel.ReadReplyAsync(connection, ConnectReplyFirstRead, cancellationToken).ConfigureAwait(false) is not { } header)
        {
            unreadableReply.Value = CannotComplete(host, 0);
            return SocksProxyTunnel.Failed(CurlProxyCode.Closed, SocksProxyTunnel.ProxyClosedMessage);
        }

        var (remainingBytes, failure) = CheckConnectReplyHeader(header, host);
        if (failure is not null)
        {
            // A refusal's own message is the "cannot complete" line.
            unreadableReply.Value = IsRefusal(header) ? null : CannotComplete(host, header[1]);
            return failure;
        }

        // CheckConnectReplyHeader counts what follows the fifth byte, five of which are read already.
        var unread = Math.Max(remainingBytes - (ConnectReplyFirstRead - 5), 0);
        return await SocksProxyTunnel.ReadReplyAsync(connection, unread, cancellationToken).ConfigureAwait(false) is null
            ? SocksProxyTunnel.Failed(CurlProxyCode.Closed, SocksProxyTunnel.ProxyClosedMessage)
            : null;
    }

    private static bool IsRefusal(byte[] header) => header[0] == 5 && header[1] != 0;

    private static string CannotComplete(string host, byte status) =>
        string.Create(CultureInfo.InvariantCulture, $"cannot complete SOCKS5 connection to {host}. ({status})");

    // Checks the reply's first five bytes, and gives the number of bytes still to read.
    private static (int RemainingBytes, ConnectResult? Failure) CheckConnectReplyHeader(byte[] header, string host)
    {
        if (header[0] != 5)
        {
            return (0, SocksProxyTunnel.Failed(CurlProxyCode.BadVersion, string.Create(CultureInfo.InvariantCulture, $"SOCKS5 reply has version {header[0]}, version should be 5.")));
        }

        if (header[1] != 0)
        {
            return (0, SocksProxyTunnel.Failed(ReplyProxyError(header[1]), CannotComplete(host, header[1])));
        }

        return RemainingAfterHeader(header[3], header[4]) is { } remainingBytes
            ? (remainingBytes, null)
            : (0, SocksProxyTunnel.Failed(CurlProxyCode.BadAddressType, "SOCKS5 reply has wrong address type."));
    }

    // The CURLPX code upstream's socks.c gives a CONNECT reply's status: RFC 1928's eight
    // failures by name, anything above them as unassigned.
    private static CurlProxyCode ReplyProxyError(byte status) => status switch
    {
        1 => CurlProxyCode.ReplyGeneralServerFailure,
        2 => CurlProxyCode.ReplyNotAllowed,
        3 => CurlProxyCode.ReplyNetworkUnreachable,
        4 => CurlProxyCode.ReplyHostUnreachable,
        5 => CurlProxyCode.ReplyConnectionRefused,
        6 => CurlProxyCode.ReplyTtlExpired,
        7 => CurlProxyCode.ReplyCommandNotSupported,
        8 => CurlProxyCode.ReplyAddressTypeNotSupported,
        _ => CurlProxyCode.ReplyUnassigned,
    };

    // The bytes after the fifth: the rest of an IPv4 or IPv6 address, or a host name whose
    // length is the fifth byte; then the two-byte port. Null for an unknown address type.
    private static int? RemainingAfterHeader(byte addressType, byte fifthByte) => addressType switch
    {
        1 => 3 + 2,
        4 => 15 + 2,
        3 => fifthByte + 2,
        _ => null,
    };
}
