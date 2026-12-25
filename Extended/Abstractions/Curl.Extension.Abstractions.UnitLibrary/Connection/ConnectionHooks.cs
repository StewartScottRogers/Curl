namespace Curl.Extension.Abstractions.Connection;

/// <summary>
/// The connection hook of the extension one option group activated (ADR-1010). A host builds it from the
/// group's <see cref="ExtensionOptionValues" /> and passes <see cref="ConnectorOver(IConnector, ITlsProvider)" /> and
/// <see cref="DatagramConnectorOver" /> to the engine; with no extension option given it holds no hook and
/// gives curl's connectors back unchanged.
/// </summary>
public sealed class ConnectionHooks
{
    private ConnectionHooks(IConnectionHook? hook, string? identity)
    {
        Hook = hook;
        Identity = identity;
    }

    /// <summary>Gets the hooks of an option group that activated no extension.</summary>
    public static ConnectionHooks None { get; } = new(null, null);

    /// <summary>Gets the activated hook, or <see langword="null" /> when none was.</summary>
    public IConnectionHook? Hook { get; }

    /// <summary>
    /// Gets the activated hook's option with its value, such as <c>--wireguard wg.conf</c>, or <see langword="null" /> without
    /// a hook. The host hands it to the connection pool, so a connection an option group without the option opened never
    /// serves a group that gave it (ADR-1813).
    /// </summary>
    public string? Identity { get; }

    /// <summary>Gets a value indicating whether the activated hook opens a tunnel (<see cref="IConnectionHook.OpensTunnel" />); <see langword="false" /> without a hook.</summary>
    public bool OpensTunnel => Hook is { OpensTunnel: true };

    /// <summary>Gives the hook the extensions' activators return for <paramref name="values" />.</summary>
    /// <param name="values">The extension options the option group gave.</param>
    /// <param name="activators">One per extension: its hook when its option was given, otherwise <see langword="null" />.</param>
    /// <returns>The activated hook, or <see cref="None" />.</returns>
    /// <exception cref="ExtensionHookConflictException">Two or more extensions' options claim the transfer's connection; the message names each option.</exception>
    public static ConnectionHooks ActivatedBy(ExtensionOptionValues values, IEnumerable<Func<ExtensionOptionValues, IConnectionHook?>> activators)
    {
        IConnectionHook[] hooks = [.. activators.Select(activator => activator(values)).OfType<IConnectionHook>()];
        return hooks.Length > 1
            ? throw new ExtensionHookConflictException($"the options {string.Join(" and ", hooks.Select(hook => $"--{hook.Option.Name}"))} each supply the connection a transfer runs over; give only one of them")
            : new ConnectionHooks(hooks.SingleOrDefault(), hooks.Select(hook => $"--{hook.Option.Name} {values.ValueOf(hook.Option)}").SingleOrDefault());
    }

    /// <summary>Gives the connector a transfer's stream connections open through.</summary>
    /// <param name="curlConnector">The connector curl would use.</param>
    /// <returns><paramref name="curlConnector" /> itself without a hook, otherwise the hook's connector.</returns>
    public IConnector ConnectorOver(IConnector curlConnector) =>
        Hook is null ? curlConnector : Hook.ConnectorOver(curlConnector);

    /// <summary>
    /// Gives the connector a transfer's stream connections open through, handing the hook curl's TLS provider so a
    /// hook that supplies only the byte stream can layer curl's TLS over it (ADR-1055).
    /// </summary>
    /// <param name="curlConnector">The connector curl would use.</param>
    /// <param name="curlTlsProvider">The TLS provider curl built from the option group's TLS options.</param>
    /// <returns><paramref name="curlConnector" /> itself without a hook, otherwise the hook's connector.</returns>
    public IConnector ConnectorOver(IConnector curlConnector, ITlsProvider curlTlsProvider) =>
        Hook is null ? curlConnector : Hook.ConnectorOver(curlConnector, curlTlsProvider);

    /// <summary>
    /// Gives the connector an extension's own requests open through (<see cref="Transfer.TransferHookServices.Connector" />): the
    /// hook's, so a tunnel carries them too, unless the hook reaches one endpoint only (ADR-1815).
    /// </summary>
    /// <param name="curlConnector">The connector curl would use.</param>
    /// <param name="curlTlsProvider">The TLS provider curl built from the option group's TLS options.</param>
    /// <returns><paramref name="curlConnector" /> itself without a hook or with a one-endpoint one, otherwise the hook's connector.</returns>
    public IConnector ExtensionRequestConnectorOver(IConnector curlConnector, ITlsProvider curlTlsProvider) =>
        Hook is null || Hook.ReachesOneEndpointOnly ? curlConnector : Hook.ConnectorOver(curlConnector, curlTlsProvider);

    /// <summary>Gives the connector a transfer's datagram sockets open through.</summary>
    /// <param name="curlDatagramConnector">The datagram connector curl would use.</param>
    /// <returns><paramref name="curlDatagramConnector" /> itself without a hook, otherwise the hook's datagram connector.</returns>
    public IDatagramConnector DatagramConnectorOver(IDatagramConnector curlDatagramConnector) =>
        Hook is null ? curlDatagramConnector : Hook.DatagramConnectorOver(curlDatagramConnector);

    /// <summary>Gives the listener FTP's active mode (<c>-P</c>) has the server connect back to.</summary>
    /// <param name="curlListener">The listener curl would use.</param>
    /// <returns><paramref name="curlListener" /> itself without a tunnel, otherwise one that refuses, naming the hook's option (ADR-1829).</returns>
    public IConnectionListener FtpListenerOver(IConnectionListener curlListener) =>
        Hook is { OpensTunnel: true } ? new TunnelRefusingListener(Hook.Option) : curlListener;
}
