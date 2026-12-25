namespace Curl.Protocol.Abstractions;

/// <summary>
/// The transports the engine builds its own protocol handlers over, handed to the handlers an
/// extension adds (ADR-0999), so an extension's handler connects, resolves and secures its
/// connections exactly as curl's handlers do and never constructs a socket itself.
/// </summary>
/// <param name="Connector">Connects TCP; the engine's end-point recording connector, so <c>%{remote_ip}</c> and the like work for the extension's scheme too.</param>
/// <param name="DatagramConnector">Opens UDP channels; the engine's end-point recording datagram connector.</param>
/// <param name="TlsProvider">Upgrades a connection to TLS.</param>
/// <param name="DnsResolver">Resolves host names.</param>
/// <param name="ProcessStarter">
/// Starts the programs an extension runs and reads the environment it finds them in (ADR-1184);
/// <see langword="null" /> when the host gives none, and each extension then starts real processes
/// with its own <see cref="System.Diagnostics.Process" /> adapter and reads the process environment.
/// </param>
/// <param name="ReadEnvironmentVariable">
/// Reads the environment of the run, which may be its own rather than the process's (the in-process harness,
/// BL-4534); <see langword="null" /> when the host gives none, and each extension then reads the process environment.
/// </param>
/// <param name="RedirectedStandardError">
/// Gives, when asked, where the run's <c>--stderr</c> sends standard error, or <see langword="null" /> while standard
/// error is the process's own, so a program an extension starts can have its standard error sent there too;
/// <see langword="null" /> when the host never redirects it.
/// </param>
public sealed record ProtocolHandlerServices(
    IConnector Connector,
    IDatagramConnector DatagramConnector,
    ITlsProvider TlsProvider,
    IDnsResolver DnsResolver,
    IExtensionProcessStarter? ProcessStarter = null,
    Func<string, string?>? ReadEnvironmentVariable = null,
    Func<Stream?>? RedirectedStandardError = null);
