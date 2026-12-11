using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// What a host's extensions put around one transfer of the <see cref="ManagedCurlEngine" /> (ADR-1625): each member wraps
/// or replaces the piece of the transfer <c>EngineComposition.CreateProtocolHandlers</c> takes for it, as
/// <c>Curl.Console</c>'s composition passes them for an option group. A <see langword="null" /> member keeps curl's own
/// piece. The engine never references an extension: the host builds this from its extension catalogues.
/// </summary>
public sealed record EngineExtensionHooks
{
    /// <summary>Gets the hooks of a transfer whose extension options activate nothing.</summary>
    public static EngineExtensionHooks None { get; } = new();

    /// <summary>Gets what puts each protocol handler's transfers through the activated transfer hooks (ADR-1007).</summary>
    public Func<IProtocolHandler, IProtocolHandler>? HandlerHooks { get; init; }

    /// <summary>Gets what gives the activated connection hook's connector over curl's connector and TLS provider (ADR-1010, ADR-1055).</summary>
    public Func<IConnector, ITlsProvider, IConnector>? ConnectorOver { get; init; }

    /// <summary>Gets what gives the activated connection hook's datagram connector over curl's (ADR-1010).</summary>
    public Func<IDatagramConnector, IDatagramConnector>? DatagramConnectorOver { get; init; }

    /// <summary>Gets what gives the activated resolver hook's resolver over curl's (ADR-1012).</summary>
    public Func<IDnsResolver, IDnsResolver>? ResolverOver { get; init; }

    /// <summary>Gets what puts the connector through the activated certificate checks (ADR-1016).</summary>
    public Func<IConnector, IConnector>? CertificateCheckingConnectorOver { get; init; }

    /// <summary>Gets what puts the TLS provider through the activated certificate checks, for in-place upgrades (ADR-1016).</summary>
    public Func<ITlsProvider, ITlsProvider>? CertificateCheckingTlsProviderOver { get; init; }
}
