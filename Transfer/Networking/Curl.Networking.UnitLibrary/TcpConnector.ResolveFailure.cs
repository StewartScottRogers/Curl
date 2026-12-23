using System.Net;
using System.Net.Sockets;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    /// <summary>
    /// Reports an empty answer: exit 7 for an IP address literal that <c>-4</c> or <c>-6</c> leaves nothing to dial off
    /// Windows (curl 8.18.0 on Linux, CGR-186), otherwise <see cref="HostNotResolved" />.
    /// </summary>
    private ConnectResult NothingToDial(ConnectTarget target, ConnectDestination destination, DnsLookupFailure failure, bool fromCache) =>
        AddressFamilyFilter.IsRefusedLiteral(destination.Host, addressFamily, !FiltersAddressLiterals)
            ? ConnectResult.Failed(CurlExitCode.CouldntConnect, $"Failed to connect to {HostWithoutZoneId(target.Host)}:{target.Port} after 0 ms: Could not connect to server")
            : HostNotResolved(target, destination, failure, fromCache);

    /// <summary>
    /// Fails a connect whose host did not resolve with exit 6 (or 43), first writing, unless the DNS
    /// cache answered, the <c>-v</c> lines curl 8.21.0 writes once its resolver answered nothing for a host
    /// (measured, BL-1157 Notes): <c>Could not resolve host: &lt;host&gt;</c>, twice from the
    /// system's threaded resolver and so from every resolver but DoH and an <see cref="IDohUrlDnsResolver" />,
    /// which write it once (ADR-0366, BL-3916), then
    /// <c>Could not resolve: &lt;host&gt;:&lt;port&gt;</c>, around which a
    /// <see cref="DnsFilterTraceEvents" /> writes its own. A negative DNS cache entry writes
    /// <c>Could not resolve host: &lt;host&gt;</c> once, <c>Could not resolve: &lt;host&gt;:&lt;port&gt;</c>
    /// and <c>Could not resolve: &lt;host&gt;</c> (measured, BL-1181 Notes). A
    /// <see cref="ConnectTarget.IsForwardProxy" /> target names the proxy, so its name failing is exit 5
    /// <c>Could not resolve proxy: &lt;proxy&gt;</c>, as curl 8.22.0 reports <c>-x</c>, <c>--proxy1.0</c> and an
    /// <c>https://</c> proxy (measured, BL-3168).
    /// </summary>
    private ConnectResult HostNotResolved(ConnectTarget target, ConnectDestination destination, DnsLookupFailure failure, bool fromCache)
    {
        var notResolved = target.IsForwardProxy ? CurlExitCode.CouldntResolveProxy : CurlExitCode.CouldntResolveHost;
        var (exitCode, message) = ReportNotResolved(target.Events, destination, notResolved, failure, fromCache);
        return ConnectResult.Failed(exitCode, message);
    }

    /// <summary>
    /// Writes the <c>-v</c> lines of <see cref="HostNotResolved" /> for a name that did not resolve and gives
    /// the connect's exit code and message: <paramref name="notResolved" />, naming a proxy when it is
    /// <see cref="CurlExitCode.CouldntResolveProxy" /> and a host otherwise, or the resolver's own failure
    /// (43 or 27), which writes no line unless the DNS cache answered.
    /// </summary>
    private (CurlExitCode ExitCode, string Message) ReportNotResolved(
        ITransferEvents events,
        ConnectDestination destination,
        CurlExitCode notResolved,
        DnsLookupFailure failure,
        bool fromCache)
    {
        // A proxy named in Unicode is reported in its punycode form, as curl 8.24.0 does (BL-6801); a target's
        // host arrives in punycode already.
        if (notResolved == CurlExitCode.CouldntResolveProxy)
        {
            destination = destination with { Host = ConnectToMappings.IdnForm(destination.Host) };
        }

        var subject = notResolved == CurlExitCode.CouldntResolveProxy ? "proxy" : "host";
        var (exitCode, message) = NameResolutionFailure.Describe(notResolved, subject, destination.Host, destination.Port, failure);
        if (fromCache)
        {
            ReportNegativeEntryFailed(events, destination, message);
        }
        else if (exitCode == notResolved)
        {
            ReportLookUpFailed(events, destination, message);
        }

        return (exitCode, message);
    }

    /// <summary>
    /// Resolves the proxy a connect dials first and, when it has no address, writes the resolve failure lines
    /// and gives exit 5 (or the resolver's own failure), as curl 8.22.0 does for a tunnelling and a SOCKS
    /// proxy (measured, BL-6161). A proxy reached over a Unix domain socket has nothing to resolve: no address, exit 0
    /// and no message.
    /// </summary>
    private async ValueTask<(IReadOnlyList<IPAddress> Addresses, CurlExitCode ExitCode, string? ErrorMessage)> ResolveProxyAsync(
        ProxyEndpoint proxy,
        ConnectTarget target,
        ITransferEvents failureEvents,
        CancellationToken cancellationToken)
    {
        if (proxy.UnixSocketPath is not null)
        {
            return ([], CurlExitCode.Ok, null);
        }

        var (resolution, fromCache) = await ResolveNotingCacheAsync(proxy.Host, proxy.Port, target, failureEvents, cancellationToken).ConfigureAwait(false);
        if (resolution.Addresses.Count > 0)
        {
            return (resolution.Addresses, CurlExitCode.Ok, null);
        }

        var destination = new ConnectDestination(proxy.Host, proxy.Port, IsMapped: false, ParseError: null);
        var (exitCode, message) = ReportNotResolved(failureEvents, destination, CurlExitCode.CouldntResolveProxy, resolution.Failure, fromCache);
        return ([], exitCode, message);
    }

    /// <summary>
    /// Resolves the destination a SOCKS4 or SOCKS5 handshake sends an address for and, when the answer holds none
    /// it can send (an IPv4 one for SOCKS4), writes a direct connect's resolve failure lines, as curl 8.22.0 does
    /// (measured, BL-6161).
    /// </summary>
    private async ValueTask<DnsResolution> ResolveForSocksAsync(
        string host,
        int port,
        ProxyKind socksKind,
        ConnectTarget target,
        CancellationToken cancellationToken)
    {
        var (resolution, fromCache) = await ResolveNotingCacheAsync(host, port, target, cancellationToken).ConfigureAwait(false);
        if (!resolution.Addresses.Any(address => socksKind != ProxyKind.Socks4 || address.AddressFamily == AddressFamily.InterNetwork))
        {
            var destination = new ConnectDestination(host, port, IsMapped: false, ParseError: null);
            ReportNotResolved(target.Events, destination, CurlExitCode.CouldntResolveHost, resolution.Failure, fromCache);
        }

        return resolution;
    }

    /// <summary>
    /// Where a QUIC connect's resolve failure lines, a negative DNS cache entry's <c>Negative DNS entry</c>
    /// among them, go: nowhere when a TCP attempt takes part in the same race
    /// (<c>--http3</c>, or one an <c>--alt-svc</c> entry put first), whose resolve writes them, so a transfer
    /// writes them once, as curl does (measured, BL-6161); else the target's events.
    /// </summary>
    private ITransferEvents QuicResolveFailureEvents(ConnectTarget target) =>
        HttpsConnectSecondAttemptVersion is null && target.TcpFirstAttemptVersion is null ? target.Events : NoTransferEvents.Instance;

    /// <summary>
    /// Reports the refusal to connect to a <c>.onion</c> name, made before any <c>--resolve</c> entry, cached answer or
    /// look-up, as curl 8.21.0 reports it before its exit 6 <c>Not resolving .onion address (RFC 7686)</c>: the
    /// <c>-v</c> lines <c>Not resolving .onion address (RFC 7686)</c>, <c>Could not resolve:
    /// &lt;host&gt;:&lt;port&gt;</c> and <c>Could not resolve: &lt;host&gt;</c> (measured, BL-1394).
    /// </summary>
    private static void ReportOnionRefused(ITransferEvents events, ConnectDestination destination)
    {
        events.ReportInfo(OnionAddress.RefusalMessage);
        events.ReportInfo(DnsFilterTraceEvents.CouldNotResolveLine(destination.Host, destination.Port));
        events.ReportInfo(DnsFilterTraceEvents.CouldNotResolveLine(destination.Host));
    }

    private static void ReportNegativeEntryFailed(ITransferEvents events, ConnectDestination destination, string message)
    {
        events.ReportInfo(message);
        events.ReportInfo(DnsFilterTraceEvents.CouldNotResolveLine(destination.Host, destination.Port));
        events.ReportInfo(DnsFilterTraceEvents.CouldNotResolveLine(destination.Host));
    }

    private void ReportLookUpFailed(ITransferEvents events, ConnectDestination destination, string message)
    {
        events.ReportInfo(message);
        if (KindOfResolver is not (DohDnsResolver or IDohUrlDnsResolver))
        {
            events.ReportInfo(message);
        }

        events.ReportInfo(DnsFilterTraceEvents.CouldNotResolveLine(destination.Host, destination.Port));
    }
}
