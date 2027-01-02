using Curl.Extension.Abstractions.Connection;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Abstractions.Transfer;

/// <summary>
/// What the host gives a transfer hook to make its own requests before or around the transfer (ADR-1039):
/// curl's connector, which opens TLS when <see cref="ConnectTarget.UseTls" /> asks and goes through the
/// proxy the target names, and a listener for a port on the loopback address, such as an OAuth 2.0
/// redirect URI's.
/// </summary>
/// <param name="connector">The option group's connector, the one curl's own handlers connect through.</param>
/// <param name="listener">Listens on a local port for connections made to the hook.</param>
public sealed class TransferHookServices(IConnector connector, IConnectionListener listener)
{
    /// <summary>Gets the option group's connector, the one curl's own handlers connect through.</summary>
    public IConnector Connector { get; } = connector ?? throw new ArgumentNullException(nameof(connector));

    /// <summary>
    /// Gets the connector the transfer itself goes over, for a hook that carries the transfer in curl's handler's place, such
    /// as <c>--ws-extended-connect</c> (ADR-2064): the activated connection hook's, even one that reaches one endpoint only
    /// (<c>--npipe</c>, <c>--vm-socket</c>), which <see cref="Connector" /> leaves aside. <see cref="Connector" /> where the
    /// host gives none.
    /// </summary>
    public IConnector TransferConnector { get => field ?? Connector; init; }

    /// <summary>Gets the listener for a local port connections are made to the hook on.</summary>
    public IConnectionListener Listener { get; } = listener ?? throw new ArgumentNullException(nameof(listener));

    /// <summary>
    /// Gets the hook that lends its DPoP key for binding tokens, or <see langword="null" /> when none of the transfer's
    /// hooks is one.
    /// </summary>
    public IDpopKeySource? DpopKeySource { get; init; }

    /// <summary>
    /// Gets whether the handler the hooks wrap can never be handed an authorization and refuses a transfer that carries one
    /// (<see cref="IAuthorizationRefusingProtocolHandler" />), so a hook that would fetch a token first refuses it instead (EXT-208).
    /// </summary>
    public bool HandlerRefusesAuthorization { get; init; }

    /// <summary>Gets curl's content decoding for a recorded body; <see langword="null" /> when the host lends none.</summary>
    public RecordedContentDecoding? ContentDecoding { get; init; }

    /// <summary>
    /// Gets the transfer's standard input, the stream <c>-d @-</c> and <c>-T -</c> read (ADR-1633): the process's standard
    /// input in the console, the <c>curl</c> tool's <c>stdin</c> in curl-mcp, <c>CurlRequest.StandardInput</c> in <c>Curl.Api</c> (ADR-1636), and an empty stream where the host has none
    /// (<see cref="Stream.Null" />). A hook that reads typed input reads this, never <see cref="Console" />.
    /// </summary>
    public Stream StandardInput { get; init; } = Stream.Null;

    /// <summary>
    /// Gets where the transfer's hooks write what they tell the user, the run's standard error (ADR-1635): the process's in the
    /// console, the <c>curl</c> tool's <c>standardError</c> in curl-mcp, <c>CurlRequest.StandardError</c> in <c>Curl.Api</c> (ADR-1636), and <see cref="TextWriter.Null" /> where the host has
    /// none. A hook that writes a notice, such as <c>--oauth2-device</c>'s sign-in line, writes it here and
    /// never to <see cref="Console" />.
    /// </summary>
    public TextWriter StandardError { get; init; } = TextWriter.Null;

    /// <summary>
    /// Gets what chooses the proxy for a hook's own request by that request's URL, as curl chooses one for a URL it fetches
    /// (ADR-1662): <c>Curl.Console</c> and <c>Curl.Api</c> fill it from the transfer's proxy options and the proxy environment
    /// variables; <see langword="null" /> where the host has none, and then <see cref="EndpointProxySelectorFor" /> gives the
    /// transfer's own proxy for every endpoint.
    /// </summary>
    public EndpointProxySelector? EndpointProxySelector { get; init; }

    /// <summary>
    /// Gives what chooses the proxy for a hook's own requests made for <paramref name="context" />: the host's
    /// <see cref="EndpointProxySelector" />, or, where the host gives none, one that chooses the transfer's proxy
    /// (<see cref="ITransferContext.Proxy" />) for every endpoint (ADR-1621).
    /// </summary>
    /// <param name="context">The transfer the hook runs for.</param>
    /// <returns>The selector.</returns>
    public EndpointProxySelector EndpointProxySelectorFor(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return EndpointProxySelector ?? EndpointProxySelection.Always(context.Proxy);
    }

    /// <summary>Gives these services for a transfer through <paramref name="handler" />, with the DPoP key source among <paramref name="hooks" />, the first when there are several.</summary>
    /// <param name="hooks">The transfer's hooks.</param>
    /// <param name="handler">The handler the hooks wrap.</param>
    /// <returns>The services the hooks are given: these themselves when no hook holds a key and the handler takes an authorization.</returns>
    internal TransferHookServices ForHandler(IReadOnlyList<ITransferHook> hooks, IProtocolHandler handler)
    {
        IDpopKeySource? source = hooks.OfType<IDpopKeySource>().FirstOrDefault();
        bool refuses = handler is IAuthorizationRefusingProtocolHandler;
        return source is null && !refuses ? this : new(Connector, Listener) { TransferConnector = TransferConnector, DpopKeySource = source, HandlerRefusesAuthorization = refuses, StandardInput = StandardInput, StandardError = StandardError, EndpointProxySelector = EndpointProxySelector, ContentDecoding = ContentDecoding };
    }
}
