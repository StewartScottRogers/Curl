using Curl.Api.Codes;
using Curl.Api.Errors;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Api.Options.Tls;
using Curl.Core;
using Curl.Engine;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Resolution;
using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.Composition;
using Curl.Extension.RateLimit;

namespace Curl.Api;

/// <summary>
/// Activates the extensions' hooks for a transfer's extension option values (ADR-1625), as <c>Curl.Console</c>'s
/// composition activates them for an option group: the transfer hooks (ADR-1007), the one connection hook (ADR-1010),
/// the one resolver hook (ADR-1012) and the certificate checks (ADR-1016), each from its catalogue. What the composition
/// refuses - two options that claim the same connection or resolver, a connection option beside
/// <c>CURLOPT_UNIX_SOCKET_PATH</c>, a value an extension refuses - throws <see cref="CurlException"/> with
/// <see cref="CurlCode.FailedInit"/> (the tool's exit 2) and the tool's message.
/// </summary>
/// <param name="transferActivators">One per extension: its transfer hook when its option is set.</param>
/// <param name="connectionActivators">One per extension: its connection hook when its option is set.</param>
/// <param name="resolverActivators">One per extension: its resolver hook when its option is set.</param>
/// <param name="certificateCheckActivators">One per extension: its certificate check when its option is set.</param>
internal sealed class ExtensionHookActivation(
    IReadOnlyList<Func<ExtensionOptionValues, ITransferHook?>> transferActivators,
    IReadOnlyList<Func<ExtensionOptionValues, IConnectionHook?>> connectionActivators,
    IReadOnlyList<Func<ExtensionOptionValues, IResolverHook?>> resolverActivators,
    IReadOnlyList<Func<ExtensionOptionValues, ICertificateCheckHook?>> certificateCheckActivators)
{
    /// <summary>Gets the activation over every registered extension's catalogue entries.</summary>
    internal static ExtensionHookActivation Registered { get; } = new(
        ExtensionTransferHookCatalogue.Entries,
        ExtensionConnectionHookCatalogue.Entries,
        ExtensionResolverHookCatalogue.Entries,
        ExtensionCertificateCheckHookCatalogue.Entries);

    /// <summary>
    /// The activation one <see cref="CurlClient"/>'s transfers share (ADR-1629): this one, with the registered
    /// <c>--ratelimit-pace</c> activator, which gives each transfer its own hook, replaced by one that gives every
    /// transfer of the client the same hook. The console's option group shares that hook across its transfers; a
    /// client's requests are each their own option group, so without this the hold a response records would die with
    /// its request and the next request to the same origin would be sent into the used-up quota.
    /// </summary>
    /// <returns>The client's activation.</returns>
    internal ExtensionHookActivation ForOneClient()
    {
        Func<ExtensionOptionValues, ITransferHook?> perTransferPace = RateLimitExtension.HookFor;
        Func<ExtensionOptionValues, ITransferHook?> perClientPace = RateLimitExtension.SharedHookActivator();
        return new(
            [.. transferActivators.Select(activator => activator.Equals(perTransferPace) ? perClientPace : activator)],
            connectionActivators,
            resolverActivators,
            certificateCheckActivators);
    }

    /// <summary>
    /// The hooks the engine puts <paramref name="transfer"/> through, the transfer hooks lent its connector and listener
    /// (ADR-1039), and they and the resolver hook its proxy choice for their own requests
    /// (<see cref="EngineExtensionTransfer.TrySelectEndpointProxy"/>, ADR-1662, ADR-1701).
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The hooks.</returns>
    /// <exception cref="CurlException">The composition refuses the transfer's extension options.</exception>
    internal EngineExtensionHooks HooksFor(EngineExtensionTransfer transfer) =>
        Activated(
            transfer.Options,
            new TransferHookServices(transfer.Connector, transfer.Listener)
            {
                TransferConnector = transfer.TransferConnector,
                StandardInput = transfer.Options.ExtensionStandardInput ?? Stream.Null,
                StandardError = transfer.Options.ExtensionStandardError ?? TextWriter.Null,
                EndpointProxySelector = transfer.TrySelectEndpointProxy,
                ContentDecoding = Curl.Original.Protocol.Http.HttpRecordedContent.DecodeAsync,
            },
            transfer.TrySelectEndpointProxy);

    /// <summary>Activates the hooks for <paramref name="options"/> and drops them, so a request the composition refuses fails before its transfer starts.</summary>
    /// <param name="options">The transfer's options.</param>
    /// <exception cref="CurlException">The composition refuses the options' extension options.</exception>
    internal void RefuseWhatTheCompositionRefuses(EasyOptions options) =>
        _ = Activated(options, null, EndpointProxySelection.Always(null));

    /// <summary>
    /// The extension option values the hooks read, as <c>Curl.Console</c>'s <c>ExtensionOptionValuesOf</c> gives an option
    /// group's: the request's, with the transfer's TLS trust settings (<c>-k</c>, <c>--cacert</c> and the rest), its
    /// <c>--resolve</c>, <c>--connect-to</c> and <c>--preproxy</c> values, its client certificates (<c>--cert</c>, <c>--key</c>,
    /// <c>--proxy-cert</c> and their types) and its SSH trust (<c>--knownhosts</c>, <c>--hostpubsha256</c>) (BL-6726).
    /// </summary>
    /// <param name="options">The transfer's options.</param>
    /// <returns>The values.</returns>
    internal static ExtensionOptionValues ValuesOf(EasyOptions options) =>
        new(
            options.ExtensionOptions,
            TlsTrustOf(options.Tls),
            new ExtensionConnectionOverrides(options.Network.Resolve, options.Network.ConnectTo, options.Proxy.PreProxy)
            {
                RoutingOptions = ExtensionConnectionOverrides.RoutingOptionsOf(
                    ("unix-socket", options.Network.UnixSocketPath),
                    ("doh-url", options.Network.DohUrl),
                    ("dns-servers", options.Network.DnsServers)),
            },
            ClientCertificatesOf(options.Tls),
            new ExtensionSshTrust(options.Protocols.Ssh.KnownHostsFile, options.Protocols.Ssh.HostPublicKeySha256));

    private static ExtensionClientCertificates ClientCertificatesOf(EasyTlsOptions tls) =>
        new(tls.Origin.Certificate, tls.Origin.CertificateType, tls.Origin.Key, tls.Proxy.Certificate, tls.Proxy.CertificateType, tls.Proxy.Key);

    private static ExtensionTlsTrust TlsTrustOf(EasyTlsOptions tls) =>
        new(
            !tls.Origin.VerifyPeer, tls.Origin.CertificateAuthorityFile, tls.Origin.CertificateAuthorityPath, (tls.Origin.SslOptions & SslOptions.NoRevoke) != 0, tls.Origin.PinnedPublicKey,
            !tls.Proxy.VerifyPeer, tls.Proxy.CertificateAuthorityFile, tls.Proxy.CertificateAuthorityPath, tls.Proxy.PinnedPublicKey,
            (tls.Origin.SslOptions & SslOptions.RevokeBestEffort) != 0, tls.VerifyStatus, tls.Origin.RevocationListFile, tls.Proxy.RevocationListFile);

    private EngineExtensionHooks Activated(EasyOptions options, TransferHookServices? services, EndpointProxySelector selectProxy)
    {
        try
        {
            return HooksOf(ValuesOf(options), options.Network, services, selectProxy);
        }
        catch (ExtensionHookConflictException conflict)
        {
            throw new CurlException(CurlCode.FailedInit, conflict.Message);
        }
        catch (ArgumentException badValue) when (badValue.GetType() == typeof(ArgumentException))
        {
            throw new CurlException(CurlCode.FailedInit, badValue.Message.Replace($" (Parameter '{badValue.ParamName}')", string.Empty, StringComparison.Ordinal));
        }
    }

    private EngineExtensionHooks HooksOf(ExtensionOptionValues values, EasyNetworkOptions network, TransferHookServices? services, EndpointProxySelector selectProxy)
    {
        TransferHooks transferHooks = TransferHooks.ActivatedBy(values, transferActivators, services);
        ConnectionHooks connectionHooks = ConnectionHooks.ActivatedBy(values, connectionActivators);
        CurlSocketConnectionConflict.RefuseBesideCurlSocket(connectionHooks, CurlSocketOptionOf(network));
        CertificateCheckHooks certificateChecks = CertificateChecksOf(values, network, selectProxy);
        CertificateCheckHooks resolverChecks = CertificateChecksOf(values, network, selectProxy).RefusingLookupsBesideTunnelOf(connectionHooks);
        ResolverHooks resolverHooks = ResolverHooks.ActivatedBy(values, resolverActivators, network.DohUrl is not null).CheckedBy(resolverChecks).Through(selectProxy);
        return new EngineExtensionHooks
        {
            HandlerHooks = transferHooks.Around,
            ConnectorOver = connectionHooks.ConnectorOver,
            ExtensionRequestConnectorOver = connectionHooks.ExtensionRequestConnectorOver,
            ConnectionIdentity = connectionHooks.Identity,
            DatagramConnectorOver = connectionHooks.DatagramConnectorOver,
            FtpListenerOver = connectionHooks.FtpListenerOver,
            ResolverOver = resolverHooks.ResolverOver,
            CertificateCheckOptions = CertificateCheckOptionsOf(values, certificateChecks, connectionHooks),
            ResolverRefusalNamingDatagramConnectorOver = certificateChecks.DatagramConnectorOver,
            CertificateCheckingConnectorOver = certificateChecks.ConnectorOver,
            ResolverCertificateCheckingConnectorOver = resolverChecks.ConnectorOver,
            LendTunnelToCertificateChecks = (connector, tlsProvider, datagramConnector) => certificateChecks.LookUpThroughTunnelOf(connectionHooks, connector, tlsProvider, datagramConnector),
            CertificateCheckingTlsProviderOver = certificateChecks.TlsProviderOver,
        };
    }

    // The checks' own lookups go through the proxy the transfer's options select for the server they ask (ADR-2004).
    private CertificateCheckHooks CertificateChecksOf(ExtensionOptionValues values, EasyNetworkOptions network, EndpointProxySelector selectProxy) =>
        CertificateCheckHooks.ActivatedBy(values, certificateCheckActivators)
            .LookingUpThroughProxyOf(EndpointProxySelection.AlsoBySchemesOf(selectProxy, [UrlSchemeGuesser.AddScheme(network.Url ?? string.Empty, network.DefaultProtocol)]));

    // The activated checks' options, each followed by its value, and then the tunnel, if any, their lookups go through (ADR-1828).
    private static string[] CertificateCheckOptionsOf(ExtensionOptionValues values, CertificateCheckHooks checks, ConnectionHooks connectionHooks)
    {
        string[] tunnel = checks.Hooks.Count > 0 && connectionHooks.OpensTunnel ? [connectionHooks.Identity!] : [];
        return [.. checks.Hooks.SelectMany(hook => (string[])[$"--{hook.Option.Name}", values.ValueOf(hook.Option)!]), .. tunnel];
    }

    // The curl socket option the transfer sets, by its command-line name (ADR-1270), or null for none.
    private static string? CurlSocketOptionOf(EasyNetworkOptions network) =>
        network.UnixSocketPath is not null ? "unix-socket" : network.AbstractUnixSocket is not null ? "abstract-unix-socket" : null;
}
