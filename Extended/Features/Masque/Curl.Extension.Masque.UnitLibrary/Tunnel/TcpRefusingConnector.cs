using Curl.Protocol.Abstractions;

namespace Curl.Extension.Masque.Tunnel;

/// <summary>
/// A transfer's connector under <c>--masque</c> (ADR-1813): QUIC goes through curl's connector, whose datagram channels the
/// <see cref="MasqueDatagramConnector" /> opens through the MASQUE proxy, and TCP, which the tunnel does not carry, is
/// refused. A TCP connection would reach the server from this machine, which the option is given to prevent: the TCP half
/// of an <c>--http3</c> connect, a transfer without HTTP/3, or a redirect to <c>http://</c>.
/// </summary>
/// <param name="curlConnector">The connector curl would use.</param>
internal sealed class TcpRefusingConnector(IConnector curlConnector) : IConnector
{
    /// <inheritdoc />
    public IReadOnlyList<string> HttpOverTlsApplicationProtocols => curlConnector.HttpOverTlsApplicationProtocols;

    /// <summary>Refuses a TCP connection with exit 7, opening nothing.</summary>
    /// <param name="target">The target.</param>
    /// <param name="cancellationToken">Not used: nothing is waited for.</param>
    /// <returns>The refusal.</returns>
    public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        return ValueTask.FromResult(ConnectResult.RefusedBeforeOpening(
            CurlExitCode.CouldntConnect,
            $"--masque carries only UDP, such as HTTP/3, so no TCP connection to {target.Host} port {target.Port} is opened"));
    }

    /// <summary>Opens a QUIC connection through curl's connector, unless the transfer also has a proxy, whose tunnel would replace the MASQUE one.</summary>
    /// <param name="target">The target.</param>
    /// <param name="cancellationToken">Cancels the connect.</param>
    /// <returns>Curl's connector's result, or the refusal.</returns>
    public ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.Proxy is { } proxy
            ? ValueTask.FromResult(MultiplexedConnectResult.RefusedBeforeOpening(CurlExitCode.CouldntConnect, SecondProxyRefusal(target, proxy)))
            : curlConnector.ConnectMultiplexedAsync(target, cancellationToken);
    }

    /// <summary>Opens a session on a QUIC connection through curl's connector, so its pool shares the connection, unless the transfer also has a proxy.</summary>
    /// <param name="target">The target.</param>
    /// <param name="openSession">Opens the session on the connection.</param>
    /// <param name="cancellationToken">Cancels the connect.</param>
    /// <returns>Curl's connector's result, or the refusal.</returns>
    public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.Proxy is { } proxy
            ? ValueTask.FromResult(ConnectResult.RefusedBeforeOpening(CurlExitCode.CouldntConnect, SecondProxyRefusal(target, proxy)))
            : curlConnector.ConnectMultiplexedSessionAsync(target, openSession, cancellationToken);
    }

    private static string SecondProxyRefusal(ConnectTarget target, ProxyEndpoint proxy) =>
        $"--masque cannot be combined with the proxy {proxy.Host}:{proxy.Port}, so {target.Host} port {target.Port} is not connected to; give --noproxy or leave one out";
}
