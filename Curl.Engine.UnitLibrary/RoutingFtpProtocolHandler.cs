using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Serves the FTP handler's schemes, <c>ftp</c> and <c>ftps</c>, by routing each transfer to
/// the handler curl performs it with: an <c>ftp</c> one forwarded through an HTTP or HTTPS proxy
/// goes to the HTTP handler, as curl forwards <c>curl -x http://p ftp://h/f</c> as
/// <c>GET ftp://h/f HTTP/1.1</c> (ADR-0056, rule 3; measured in BL-330's Notes, and for an HTTPS
/// proxy in BL-6126's), and every other goes to the FTP handler (ADR-0323).
/// </summary>
/// <remarks>
/// Only an <c>ftp</c> transfer through an <see cref="ProxyKind.Http" />,
/// <see cref="ProxyKind.Http10" /> or <see cref="ProxyKind.Https" /> proxy without <c>-p</c>
/// forwards. Any other transfer - no proxy, <c>-p</c>, a SOCKS proxy, or an <c>ftps</c> URL,
/// which curl 8.21.0 tunnels through an HTTP proxy with <c>CONNECT h:990</c> even without
/// <c>-p</c> (measured, BL-458) - talks FTP to the server, tunnelled through the proxy when there
/// is one.
/// </remarks>
/// <param name="httpHandler">The HTTP handler a forwarded <c>ftp</c> transfer is performed by.</param>
/// <param name="ftpHandler">The FTP handler every other transfer is performed by, and whose schemes this handler serves.</param>
internal sealed class RoutingFtpProtocolHandler(IProtocolHandler httpHandler, IProtocolHandler ftpHandler) : IProtocolHandler
{
    /// <summary>The one scheme an HTTP or HTTPS proxy forwards.</summary>
    private const string FtpScheme = "ftp";

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes => ftpHandler.SupportedSchemes;

    /// <summary>
    /// Performs a forwarded <c>ftp</c> transfer with the HTTP handler, and any other with the
    /// FTP handler. A forwarded transfer's result, successful or not, names the scheme of the
    /// protocol spoken to the proxy, <c>https</c> for an HTTPS proxy and <c>http</c> otherwise, as
    /// its <see cref="TransferResult.ConnectionScheme" />, as curl reports it (measured, BL-6098
    /// and BL-6126).
    /// </summary>
    /// <param name="context">The transfer to perform.</param>
    /// <returns>The result of the handler the transfer was routed to.</returns>
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context) =>
        ForwardingProxyOf(context) is { } proxy
            ? (await httpHandler.ExecuteAsync(context).ConfigureAwait(false)) with { ConnectionScheme = SchemeSpokenTo(proxy) }
            : await ftpHandler.ExecuteAsync(context).ConfigureAwait(false);

    /// <summary>
    /// Gives the HTTP or HTTPS proxy an <c>ftp</c> transfer without <c>-p</c> is forwarded
    /// through, or <see langword="null" /> when the transfer is not forwarded.
    /// </summary>
    private static ProxyEndpoint? ForwardingProxyOf(ITransferContext context) =>
        context.Url.Scheme == FtpScheme
        && context.Http is { ProxyTunnel: false, ForwardProxy: { } proxy }
        && IsHttpOrHttps(proxy.Kind)
            ? proxy
            : null;

    /// <summary>Tells whether a proxy of <paramref name="kind" /> is spoken to with HTTP or HTTPS.</summary>
    private static bool IsHttpOrHttps(ProxyKind kind) => kind is ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https;

    /// <summary>The scheme of the protocol a forwarded transfer speaks to <paramref name="proxy" />.</summary>
    private static string SchemeSpokenTo(ProxyEndpoint proxy) => proxy.Kind == ProxyKind.Https ? "https" : "http";
}
