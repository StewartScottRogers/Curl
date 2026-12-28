using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The production <see cref="IDatagramConnector" /> for UDP: applies the <c>--connect-to</c>
/// mappings, resolves the host through the <c>--resolve</c> entries or the
/// <see cref="IDnsResolver" />, and opens a <see cref="UdpDatagramChannel" /> whose
/// <see cref="IDatagramChannel.ServerEndPoint" /> is the first resolved address that a socket
/// can be opened for, at the (mapped) port.
/// </summary>
public sealed class UdpDatagramConnector : IDatagramConnector
{
    private readonly IDnsResolver _dnsResolver;
    private readonly TimeProvider _timeProvider;
    private LocalBinding? localBinding;
    private UnixSocketAddress? unixSocket;
    private DnsCache? dnsCache;
    private readonly Func<IPEndPoint, IDatagramChannel> _openChannel;
    private readonly ResolveOverrides _resolveOverrides;
    private readonly ConnectToMappings _connectToMappings;
    private readonly AddressFamily _addressFamily;
    private readonly NetworkDiagnosticLog _log;
    private readonly ConcurrentDictionary<string, int> _failedLookUps = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _failedLookUpsBeforeNegativeEntry;

    /// <summary>
    /// Initializes a connector that opens <see cref="UdpDatagramChannel" /> sockets.
    /// </summary>
    /// <param name="dnsResolver">Resolves a host no <c>--resolve</c> entry answers for.</param>
    /// <param name="timeProvider">Measures the time curl reports in its exit 7 message.</param>
    /// <param name="resolveOverrides">
    /// The <c>--resolve</c> entries; <see langword="null" /> for <see cref="ResolveOverrides.None" />.
    /// </param>
    /// <param name="connectToMappings">
    /// The <c>--connect-to</c> mappings; <see langword="null" /> for <see cref="ConnectToMappings.None" />.
    /// </param>
    /// <param name="addressFamily">
    /// The family <c>-4</c> or <c>-6</c> chose, or <see cref="AddressFamily.Unspecified" /> for
    /// either: a host name is opened at that family's addresses only (BL-500).
    /// </param>
    /// <param name="diagnosticLog">
    /// Where the resolve and the channel are logged (<c>--log-level</c>, BL-968);
    /// <see langword="null" /> for <see cref="NoDiagnosticLog.Instance" />.
    /// </param>
    public UdpDatagramConnector(
        IDnsResolver dnsResolver,
        TimeProvider timeProvider,
        ResolveOverrides? resolveOverrides = null,
        ConnectToMappings? connectToMappings = null,
        AddressFamily addressFamily = AddressFamily.Unspecified,
        IDiagnosticLog? diagnosticLog = null)
        : this(dnsResolver, timeProvider, serverEndPoint => new UdpDatagramChannel(serverEndPoint), resolveOverrides, connectToMappings, addressFamily, diagnosticLog)
    {
    }

    /// <summary>
    /// Initializes a connector that opens channels through <paramref name="openChannel" />,
    /// so a test drives resolution and endpoint selection without a socket.
    /// </summary>
    /// <param name="dnsResolver">Resolves a host no <c>--resolve</c> entry answers for.</param>
    /// <param name="timeProvider">Measures the time curl reports in its exit 7 message.</param>
    /// <param name="openChannel">Opens a channel to one server endpoint, or throws <see cref="SocketException" />.</param>
    /// <param name="resolveOverrides">
    /// The <c>--resolve</c> entries; <see langword="null" /> for <see cref="ResolveOverrides.None" />.
    /// </param>
    /// <param name="connectToMappings">
    /// The <c>--connect-to</c> mappings; <see langword="null" /> for <see cref="ConnectToMappings.None" />.
    /// </param>
    /// <param name="addressFamily">
    /// The family <c>-4</c> or <c>-6</c> chose, or <see cref="AddressFamily.Unspecified" /> for either.
    /// </param>
    /// <param name="diagnosticLog">
    /// Where the resolve and the channel are logged; <see langword="null" /> for <see cref="NoDiagnosticLog.Instance" />.
    /// </param>
    internal UdpDatagramConnector(
        IDnsResolver dnsResolver,
        TimeProvider timeProvider,
        Func<IPEndPoint, IDatagramChannel> openChannel,
        ResolveOverrides? resolveOverrides = null,
        ConnectToMappings? connectToMappings = null,
        AddressFamily addressFamily = AddressFamily.Unspecified,
        IDiagnosticLog? diagnosticLog = null)
    {
        _log = new NetworkDiagnosticLog(diagnosticLog ?? NoDiagnosticLog.Instance);
        _dnsResolver = dnsResolver;
        _timeProvider = timeProvider;
        _openChannel = openChannel;
        _resolveOverrides = resolveOverrides ?? ResolveOverrides.None;
        _connectToMappings = connectToMappings ?? ConnectToMappings.None;
        _addressFamily = addressFamily;
        _failedLookUpsBeforeNegativeEntry =
            (dnsResolver is ShufflingDnsResolver shuffling ? shuffling.Inner : dnsResolver) is DnsServerResolver ? 1 : 2;
    }

    /// <summary>
    /// Gets a value indicating whether a port that refuses the first datagram with an ICMP port unreachable
    /// moves the transfer to the next resolved address (EXT-100). The default is the platform build's: on
    /// Windows curl 8.23.0 ends the transfer there with <c>Received too short packet</c>, exit 7, though a
    /// <c>localhost</c> server listens only on IPv4 (BL-6404); on Linux and macOS it moves on.
    /// </summary>
    public bool MovesToNextAddressAfterRefusal { get; init; } = !OperatingSystem.IsWindows();

    /// <summary>
    /// Gets what each channel's local end is bound to (<c>--interface</c>, <c>--local-port</c>), as curl binds a UDP
    /// socket (measured with <c>tftp://</c> on curl 8.24.0); <see langword="null" /> binds nothing.
    /// </summary>
    public LocalBinding? LocalBinding
    {
        get => localBinding;
        init => localBinding = value;
    }

    /// <summary>
    /// Gets the <c>--unix-socket</c> or <c>--abstract-unix-socket</c> the run dials in place of each host. No datagram
    /// can go to it, so with one every open fails with exit 7, as curl 8.24.0 fails a <c>tftp://</c> transfer.
    /// </summary>
    public UnixSocketAddress? UnixSocket
    {
        get => unixSocket;
        init => unixSocket = value;
    }

    /// <summary>Gets what finds an <c>--interface</c>'s addresses.</summary>
    internal INetworkInterfaceLookup NetworkInterfaceLookup { get; init; } = new SystemNetworkInterfaceLookup();

    /// <summary>Gets what connects to <see cref="UnixSocket" />.</summary>
    internal ITcpDialer UnixSocketDialer { get; init; } = new TcpDialer();

    /// <summary>Gets a value indicating whether <see cref="UnixSocket" /> fails with the text of curl's Windows build.</summary>
    internal bool RunsOnWindows { get; init; } = OperatingSystem.IsWindows();

    /// <summary>Gets what opens the sockets of channels with a <see cref="LocalBinding" />.</summary>
    internal IUdpChannelOpener BoundChannelOpener { get; init; } = new UdpChannelOpener();

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// A <see cref="LocalBinding" /> that cannot be bound fails with curl's exit code for it, 45 or 43, or 7 for an
    /// address of the other family. With an interface or host to bind, only the first address that opens is tried.
    /// </para>
    /// <para>
    /// Before anything is resolved, a <c>--resolve</c> entry that did not parse, or a
    /// <c>--connect-to</c> mapping that matches and whose destination does not parse, fails
    /// with exit 49 and curl 8.21.0's message, as <see cref="TcpConnector" /> fails it. A
    /// matching mapping's host and port are resolved and opened, and a <c>--resolve</c> entry
    /// for that host and port answers in place of the <see cref="IDnsResolver" /> (measured on
    /// curl 8.21.0 with <c>tftp://</c>).
    /// </para>
    /// <para>
    /// The other messages are curl 8.21.0's, cut to 255 characters as curl cuts them (ADR-0072):
    /// <c>Could not resolve host: &lt;host&gt;</c> for exit 6, naming the mapped host, and
    /// <c>Failed to connect to &lt;host&gt;:&lt;port&gt; after &lt;n&gt; ms: Could not connect
    /// to server</c> for exit 7 when no resolved address can have a socket opened for it, with
    /// <c> via &lt;mapped host&gt;:&lt;mapped port&gt;</c> before <c>after</c> when a mapping
    /// matched, where <c>n</c> is measured by the injected <see cref="TimeProvider" />. A resolver
    /// that says why a name did not resolve adds the reason, or makes it exit 43, as
    /// <see cref="NameResolutionFailure" /> words it (BL-694).
    /// </para>
    /// <para>
    /// A host and port whose look-ups answered no address is kept as a negative DNS entry, as curl
    /// 8.22.0 keeps one: after the second such look-up with the system resolver, after the first
    /// through a <see cref="DnsServerResolver" />, and never for an exit 43 (ADR-1505). A later open
    /// for it asks nothing and fails with exit 6, its result marked
    /// <see cref="DatagramOpenResult.IsNegativeDnsCacheEntry" />. A name that is refused or does not
    /// resolve is given, mapped host and port, as <see cref="DatagramOpenResult.UnresolvedHost" />
    /// and <see cref="DatagramOpenResult.UnresolvedPort" />.
    /// </para>
    /// </remarks>
    public async ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(host);

        var destination = _connectToMappings.Map(host, port);
        if (FailureWithoutLookUp(destination) is { } refused)
        {
            return refused;
        }

        if (UnixSocket is { } address)
        {
            return await FailOverUnixSocketAsync(host, port, address, cancellationToken).ConfigureAwait(false);
        }

        var resolveStarted = _timeProvider.GetTimestamp();
        var ((addresses, failure), isFromCache) = await ResolveAsync(destination, cancellationToken).ConfigureAwait(false);
        if (addresses.Count == 0)
        {
            return NothingToOpen(destination, failure);
        }

        _log.Resolved(destination.Host, destination.Port, addresses, isFromCache, _timeProvider.GetElapsedTime(resolveStarted));
        var resolution = new DatagramResolution(destination.Host, destination.Port, addresses, isFromCache);
        var openStarted = _timeProvider.GetTimestamp();
        var (channel, openedIndex, bindFailure) = await OpenFirstAvailableAsync(addresses, destination.Port, cancellationToken).ConfigureAwait(false);
        if (channel is null)
        {
            var failed = bindFailure is { } unbound
                ? BindFailed(host, port, destination, openStarted, unbound)
                : OpenFailure(host, port, destination, openStarted);
            return failed.WithResolution(resolution);
        }

        return Opened(new PortUnreachableReportingDatagramChannel(channel, () => FailedToConnectMessage(host, port, destination, openStarted), AlternativesAfter(addresses, openedIndex, destination.Port), OpenAlternative, MovesToNextAddressAfterRefusal)).WithResolution(resolution);
    }

    /// <summary>
    /// Gives this connector without <see cref="LocalBinding" /> and <see cref="UnixSocket" />, for the Kerberos and
    /// DNS queries a transfer makes on the side, which curl binds and routes without <c>--interface</c>,
    /// <c>--local-port</c> or <c>--unix-socket</c>, and which leave no entry in the run's DNS cache.
    /// </summary>
    /// <returns>The connector.</returns>
    public UdpDatagramConnector WithoutLocalEnd()
    {
        var copy = (UdpDatagramConnector)MemberwiseClone();
        copy.localBinding = null;
        copy.unixSocket = null;
        copy.dnsCache = null;
        return copy;
    }

    /// <summary>
    /// Gives this connector answering from <paramref name="cache" /> and adding each look-up's answer to it, as curl
    /// 8.24.0 resolves a <c>tftp://</c> host through the one DNS cache every scheme uses: a second transfer to a host
    /// and port asks nothing and is reported as <c>Hostname H was found in DNS cache</c> (BL-7547). A connector not
    /// given one looks a host up at every open.
    /// </summary>
    /// <param name="cache">The run's DNS cache.</param>
    /// <returns>The connector.</returns>
    public UdpDatagramConnector WithDnsCache(DnsCache cache)
    {
        ArgumentNullException.ThrowIfNull(cache);

        var copy = (UdpDatagramConnector)MemberwiseClone();
        copy.dnsCache = cache;
        return copy;
    }

    // curl's tftp:// connects the Unix stream socket and then cannot send datagrams on it (measured, 8.24.0: the text
    // and exit code differ by platform). A socket that cannot be connected to fails as it does for a stream transfer.
    private async ValueTask<DatagramOpenResult> FailOverUnixSocketAsync(string host, int port, UnixSocketAddress address, CancellationToken cancellationToken)
    {
        try
        {
            IConnection connection = await UnixSocketDialer.DialUnixSocketAsync(address, cancellationToken).ConfigureAwait(false);
            await connection.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is SocketException or ArgumentException)
        {
            return Failure(CurlExitCode.CouldntConnect, $"Failed to connect to {host}:{port} over unix://{address.Path} after 0 ms: Could not connect to server");
        }

        return RunsOnWindows
            ? Failure(CurlExitCode.CouldntConnect, "bind() failed; Invalid arguments")
            : Failure(CurlExitCode.SendError, "Socket is connected");
    }

    // The addresses a refused first datagram moves on to. An interface or host to bind is chosen by resolving, which
    // the channel cannot wait for, so it has none.
    private List<IPEndPoint> AlternativesAfter(IReadOnlyList<IPAddress> addresses, int openedIndex, int port) =>
        LocalBinding is { InterfaceName: not null } or { HostName: not null } or { DeviceName: not null }
            ? []
            : addresses.Skip(openedIndex + 1).Select(address => new IPEndPoint(address, port)).ToList();

    private IDatagramChannel OpenAlternative(IPEndPoint next)
    {
        if (LocalBinding is not { } binding)
        {
            return _openChannel(next);
        }

        var anyAddress = next.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any;
        return BoundChannelOpener.OpenFrom(next, new IPEndPoint(anyAddress, binding.FirstPort), binding.PortCount, NoTransferEvents.Instance);
    }

    private DatagramOpenResult BindFailed(string host, int port, ConnectDestination destination, long openStarted, LocalBindFailure failure)
    {
        var exitCode = failure switch
        {
            LocalBindFailure.InterfaceFailed => CurlExitCode.InterfaceFailed,
            LocalBindFailure.BadArgument => CurlExitCode.BadFunctionArgument,
            _ => CurlExitCode.CouldntConnect,
        };
        var elapsedMilliseconds = (long)_timeProvider.GetElapsedTime(openStarted).TotalMilliseconds;
        var via = destination.IsMapped ? $" via {destination.Host}:{destination.Port}" : string.Empty;
        return Failure(exitCode, $"Failed to connect to {host}:{port}{via} after {elapsedMilliseconds} ms: {TcpConnector.DialFailureText(failure)}");
    }

    private DatagramOpenResult Failure(CurlExitCode exitCode, string message)
    {
        _log.Failed(DiagnosticLogComponents.Connect, exitCode, message);
        return DatagramOpenResult.Failed(exitCode, message);
    }

    /// <summary>
    /// The failure of an open that looks nothing up: a <c>--resolve</c> or <c>--connect-to</c> value
    /// that did not parse, a refused <c>.onion</c> name, or a negative DNS entry; else
    /// <see langword="null" />.
    /// </summary>
    private DatagramOpenResult? FailureWithoutLookUp(ConnectDestination destination)
    {
        if ((_resolveOverrides.ParseError ?? destination.ParseError) is { } parseError)
        {
            return DatagramOpenResult.Failed(_resolveOverrides.ParseFailureCodeWith(destination), parseError);
        }

        if (OnionAddress.IsRefused(destination.Host))
        {
            return NotResolved(destination, CurlExitCode.CouldntResolveHost, OnionAddress.RefusalMessage);
        }

        if (!HasNegativeDnsEntry(destination))
        {
            return null;
        }

        var (exitCode, message) = DescribeResolveFailure(destination, DnsLookupFailure.None);
        return NotResolved(destination, exitCode, message, isNegativeDnsCacheEntry: true);
    }

    /// <summary>
    /// Fails an open whose resolve left no address with exit 6 or the resolver's reason.
    /// </summary>
    private DatagramOpenResult NothingToOpen(ConnectDestination destination, DnsLookupFailure failure)
    {
        if (failure != DnsLookupFailure.BadConfiguration)
        {
            _failedLookUps.AddOrUpdate(DnsEntryKey(destination), 1, static (_, failures) => failures + 1);
        }

        var (exitCode, message) = DescribeResolveFailure(destination, failure);
        return NotResolved(destination, exitCode, message);
    }

    private static (CurlExitCode ExitCode, string Message) DescribeResolveFailure(ConnectDestination destination, DnsLookupFailure failure) =>
        NameResolutionFailure.Describe(CurlExitCode.CouldntResolveHost, "host", destination.Host, destination.Port, failure);

    private DatagramOpenResult NotResolved(ConnectDestination destination, CurlExitCode exitCode, string message, bool isNegativeDnsCacheEntry = false)
    {
        _log.Failed(DiagnosticLogComponents.Dns, exitCode, message);
        return DatagramOpenResult.Failed(exitCode, message).WithUnresolvedDestination(destination.Host, destination.Port, isNegativeDnsCacheEntry);
    }

    private bool HasNegativeDnsEntry(ConnectDestination destination) =>
        _failedLookUps.GetValueOrDefault(DnsEntryKey(destination)) >= _failedLookUpsBeforeNegativeEntry;

    private static string DnsEntryKey(ConnectDestination destination) => $"{destination.Host}:{destination.Port}";


    private DatagramOpenResult Opened(IDatagramChannel channel)
    {
        _log.DatagramChannelOpened(channel.ServerEndPoint);
        return DatagramOpenResult.Opened(channel);
    }

    // The destination's addresses, and whether a --resolve entry or the DNS cache gave them.
    private async ValueTask<(DnsResolution Resolution, bool IsFromCache)> ResolveAsync(ConnectDestination destination, CancellationToken cancellationToken)
    {
        if (AddressesWithoutLookUp(destination.Host, destination.Port) is { } known)
        {
            return (new DnsResolution(known, DnsLookupFailure.None), true);
        }

        var (addresses, failure) = await LookUpAsync(destination.Host, cancellationToken).ConfigureAwait(false);
        var dialable = AddressFamilyFilter.Dialable(destination.Host, addresses, _addressFamily);
        if (dialable.Count > 0)
        {
            KeepInDnsCache(destination, addresses, dialable);
        }

        return (new DnsResolution(dialable, failure), false);
    }

    // What a --resolve entry, or else the DNS cache, answers; null for neither. A cached entry with no address of the
    // family -4 or -6 chose is no answer, so the host is looked up again.
    private IReadOnlyList<IPAddress>? AddressesWithoutLookUp(string host, int port)
    {
        if (_resolveOverrides.Find(host, port) is { } overridden)
        {
            return AddressFamilyFilter.Dialable(host, overridden, _addressFamily);
        }

        var cached = AddressFamilyFilter.Dialable(host, dnsCache?.FindFor(host, port)?.Addresses ?? [], _addressFamily);
        return cached.Count > 0 ? cached : null;
    }

    // localhost is kept with both families, as TcpConnector keeps it.
    private void KeepInDnsCache(ConnectDestination destination, IReadOnlyList<IPAddress> lookedUp, IReadOnlyList<IPAddress> dialable) =>
        dnsCache?.Store(
            DnsCache.KeyOf(destination.Host, destination.Port),
            new DnsCacheEntry(destination.Host, destination.Port, TcpConnector.IsLocalhost(destination.Host) ? lookedUp : dialable));

    /// <summary>Asks the resolver, with its failure reason when it gives one.</summary>
    private async ValueTask<DnsResolution> LookUpAsync(string host, CancellationToken cancellationToken) =>
        _dnsResolver is IDnsResolverWithFailureReason withFailureReason
            ? await withFailureReason.ResolveWithFailureReasonAsync(host, cancellationToken).ConfigureAwait(false)
            : new DnsResolution(await _dnsResolver.ResolveAsync(host, cancellationToken).ConfigureAwait(false), DnsLookupFailure.None);

    private DatagramOpenResult OpenFailure(string host, int port, ConnectDestination destination, long openStarted)
    {
        var message = FailedToConnectMessage(host, port, destination, openStarted);
        _log.Failed(DiagnosticLogComponents.Connect, CurlExitCode.CouldntConnect, message);
        return DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, message);
    }

    /// <summary>
    /// curl's exit 7 text for <paramref name="host" />: no socket could be opened for it, or its port
    /// answered the first datagram with an ICMP port unreachable (BL-4654). Only a refusal before the channel
    /// has received any datagram is reported this way; a refusal after the server has answered is left to the handler (BL-4675).
    /// </summary>
    private string FailedToConnectMessage(string host, int port, ConnectDestination destination, long openStarted)
    {
        var elapsedMilliseconds = (long)_timeProvider.GetElapsedTime(openStarted).TotalMilliseconds;
        var via = destination.IsMapped ? $" via {destination.Host}:{destination.Port}" : string.Empty;
        return $"Failed to connect to {host}:{port}{via} after {elapsedMilliseconds} ms: Could not connect to server";
    }

    private async ValueTask<(IDatagramChannel? Channel, int Index, LocalBindFailure? BindFailure)> OpenFirstAvailableAsync(IReadOnlyList<IPAddress> addresses, int port, CancellationToken cancellationToken)
    {
        LocalBindFailure? bindFailure = null;
        for (var index = 0; index < addresses.Count; index++)
        {
            try
            {
                var serverEndPoint = new IPEndPoint(addresses[index], port);
                return (await OpenChannelAsync(serverEndPoint, cancellationToken).ConfigureAwait(false), index, null);
            }
            catch (LocalBindException exception)
            {
                bindFailure = exception.Failure;
            }
            catch (SocketException)
            {
                // An address family the host cannot open a socket for; try the next address.
            }
        }

        return (null, -1, bindFailure);
    }

    private async ValueTask<IDatagramChannel> OpenChannelAsync(IPEndPoint serverEndPoint, CancellationToken cancellationToken) =>
        LocalBinding is { } binding
            ? await LocallyBoundUdpChannel.OpenAsync(BoundChannelOpener, new LocalBindingAddressChooser(binding, NetworkInterfaceLookup, _dnsResolver), serverEndPoint, NoTransferEvents.Instance, cancellationToken).ConfigureAwait(false)
            : _openChannel(serverEndPoint);
}
