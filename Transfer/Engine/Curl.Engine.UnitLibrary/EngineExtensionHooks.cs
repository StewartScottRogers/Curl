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

    /// <summary>
    /// Gets what gives the connector the extensions' own requests open through over curl's connector and TLS provider: the
    /// activated connection hook's, so a tunnel carries a token request as it carries the transfer (ADR-1815).
    /// </summary>
    public Func<IConnector, ITlsProvider, IConnector>? ExtensionRequestConnectorOver { get; init; }

    /// <summary>
    /// Gets the option of the activated connection hook with its value, or <see langword="null" /> when none is active. The
    /// connection pool compares it, so a connection opened past a tunnel never serves a transfer that asked for one (ADR-1813).
    /// </summary>
    public string? ConnectionIdentity { get; init; }

    /// <summary>Gets what gives the activated connection hook's datagram connector over curl's (ADR-1010).</summary>
    public Func<IDatagramConnector, IDatagramConnector>? DatagramConnectorOver { get; init; }

    /// <summary>Gets what gives the listener FTP's active mode uses over curl's: one that refuses beside a tunnel (ADR-1829).</summary>
    public Func<IConnectionListener, IConnectionListener>? FtpListenerOver { get; init; }

    /// <summary>Gets what gives the activated resolver hook's resolver over curl's (ADR-1012).</summary>
    public Func<IDnsResolver, IDnsResolver>? ResolverOver { get; init; }

    /// <summary>
    /// Gets the options of the activated certificate checks, each followed by its value, such as <c>--dane</c> and
    /// <c>192.0.2.53</c>, and then the <see cref="ConnectionIdentity" /> of a tunnel, which decides where the checks may look
    /// anything up (ADR-1828); empty when no check is active. While one is, the transfer's TLS resumes no session but an FTP
    /// control connection's (ADR-1690), and only a <c>--doh-url</c> connection the same options judged is used again (ADR-1703).
    /// </summary>
    public IReadOnlyList<string> CertificateCheckOptions { get; init; } = [];

    /// <summary>Gets what names the option whose certificate check refused the DNS resolver's own server in a datagram transfer's failure (ADR-1703).</summary>
    public Func<IDatagramConnector, IDatagramConnector>? ResolverRefusalNamingDatagramConnectorOver { get; init; }

    /// <summary>Gets what puts the connector through the activated certificate checks (ADR-1016).</summary>
    public Func<IConnector, IConnector>? CertificateCheckingConnectorOver { get; init; }

    /// <summary>
    /// Gets what puts the <c>--doh-url</c> resolver's connector through the activated certificate checks (ADR-1703):
    /// <see cref="CertificateCheckingConnectorOver" /> unless the host gives another, as it does beside a tunnel, which is not
    /// open yet while the resolver looks its server up (ADR-1828).
    /// </summary>
    public Func<IConnector, IConnector>? ResolverCertificateCheckingConnectorOver { get => field ?? CertificateCheckingConnectorOver; init; }

    /// <summary>
    /// Gets what hands the activated certificate checks the activated tunnel for the lookups they make themselves, over curl's
    /// connector, TLS provider and datagram connector (ADR-1828). The engine calls it once, before any connection is opened.
    /// </summary>
    public Action<IConnector, ITlsProvider, IDatagramConnector>? LendTunnelToCertificateChecks { get; init; }

    /// <summary>Gets what puts the TLS provider through the activated certificate checks, for in-place upgrades (ADR-1016).</summary>
    public Func<ITlsProvider, ITlsProvider>? CertificateCheckingTlsProviderOver { get; init; }
}
