using System.Diagnostics.CodeAnalysis;
using Curl.Api.Options;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// The transfer a host's extensions are asked to hook (ADR-1625): its options, whose
/// <see cref="EasyOptions.ExtensionOptions" /> say which extensions it switches on, and what the engine lends the hooks
/// to make requests of their own (ADR-1039).
/// </summary>
/// <param name="Options">The transfer's options.</param>
/// <param name="Connector">The transfer's pooling connector, the one curl's own handlers connect through.</param>
/// <param name="Listener">The transfer's loopback listener.</param>
public sealed record EngineExtensionTransfer(EasyOptions Options, IConnector Connector, IConnectionListener Listener)
{
    /// <summary>
    /// Gets the connector the transfer itself goes over, for a hook that carries the transfer in curl's handler's place
    /// (ADR-2064): the activated connection hook's, even one that reaches one endpoint only. <see cref="Connector" />
    /// unless the engine gives another.
    /// </summary>
    public IConnector TransferConnector { get => field ?? Connector; init; }

    /// <summary>
    /// Gets the selector that reads the proxy environment variables for the hooks' own requests: the engine's
    /// (<see cref="ManagedEngineSharedState.ProxySelector" />), or by default one that reads none.
    /// </summary>
    internal ProxySelector ProxySelector { get; init; } = new(_ => null);

    /// <summary>
    /// Chooses the proxy for a hook's own request to <paramref name="endpoint" /> as the engine chooses one for a URL the
    /// handle fetches (<see cref="TransferProxySelection" />, EXT-220, ADR-1662): <see cref="EasyOptions.Proxy" /> when set,
    /// else the proxy variable of the endpoint's own scheme, with the handle's no-proxy list and proxy credential.
    /// </summary>
    /// <param name="endpoint">The endpoint, an absolute <c>http</c> or <c>https</c> URL.</param>
    /// <param name="proxy">The proxy, or <see langword="null" /> to connect directly or on a failure.</param>
    /// <param name="failure">Why the proxy text that applies cannot be used; <see langword="null" /> otherwise.</param>
    /// <returns><see langword="true" /> unless the request must fail with <paramref name="failure" />.</returns>
    public bool TrySelectEndpointProxy(Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return TransferProxySelection.TrySelect(
            ProxySelector,
            Options.Proxy,
            Options.Network.UnixSocketPath is not null,
            ManagedEasyTransfer.ProxyCredentialsOf(Options.Authentication),
            CurlUrl.Parse(endpoint.AbsoluteUri),
            out proxy,
            out failure,
            percentDecodesProxyUser: false);
    }
}
