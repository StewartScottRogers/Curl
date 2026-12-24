namespace Curl.Protocol.Abstractions;

/// <summary>
/// The server a connection was opened for and the way it was reached: what a TLS session received over the connection
/// may be offered to again. Two connections whose peers differ never share a session (ADR-1877).
/// </summary>
/// <param name="Scheme">The URL scheme the connection was opened for, or <c>https-proxy</c> for a handshake with an HTTPS proxy.</param>
/// <param name="Host">The server's host as the URL names it, never the address or <c>--connect-to</c> host dialled for it.</param>
/// <param name="Port">The server's port as the URL names it, never the proxy's or a dialled one.</param>
/// <param name="Route">The proxies or the Unix domain socket the connection goes through, or <see langword="null" /> when it goes to the server directly.</param>
/// <param name="DialledInstead">
/// The <c>host:port</c> a <c>--connect-to</c> mapping or an alt-svc alternative had dialled in place of the server's own, or
/// <see langword="null" />. It counts only where the server's certificate is not verified.
/// </param>
public sealed record TlsSessionPeer(string Scheme, string Host, int Port, string? Route = null, string? DialledInstead = null);
