using System.Globalization;
using System.Text;
using Curl.Extension.Abstractions.Connection;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.ObliviousDoh.Http;

/// <summary>
/// Sends one HTTP/1.1 request on its own connection, with <c>Connection: close</c>, and reads the response to the
/// close: a POST of an <c>ObliviousDoHMessage</c> to the proxy (RFC 9230 section 4.1) or a GET of the target's configs.
/// A close without <c>close_notify</c> keeps a response its own framing says is whole.
/// Each goes through the proxy chosen for its own URL (ADR-1701), and never directly when that proxy cannot be used.
/// </summary>
/// <param name="connector">Opens the connection to the URL's host or to the proxy, with TLS for an <c>https</c> URL.</param>
public sealed class ObliviousDohHttpClient(IConnector connector)
{
    /// <summary>The media type of an <c>ObliviousDoHMessage</c> (RFC 9230 section 4.1).</summary>
    public const string MessageMediaType = "application/oblivious-dns-message";

    /// <summary>The most response bytes read before the response is given up as too large.</summary>
    internal const int MaximumResponseLength = 1 << 20;

    /// <summary>
    /// Gets what chooses the proxy for each request by its own URL; by default none, to connect directly. A request whose
    /// proxy it cannot use fails as unreachable before any connection.
    /// </summary>
    public EndpointProxySelector SelectProxy { get; init; } = EndpointProxySelection.Always(null);

    /// <summary>Sends a request and reads its response.</summary>
    /// <param name="uri">The request URL.</param>
    /// <param name="body">The POST body, an <c>ObliviousDoHMessage</c>; <see langword="null" /> for a GET.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The response, or <see langword="null" /> when the connection fails or the response is malformed or too large.</returns>
    public async ValueTask<ObliviousDohHttpResponse?> SendAsync(Uri uri, byte[]? body, CancellationToken cancellationToken) =>
        (await ExchangeAsync(uri, body, cancellationToken).ConfigureAwait(false)).Response;

    /// <summary>Sends a request and reads its response, saying why the connection was not made when it was not.</summary>
    /// <param name="uri">The request URL.</param>
    /// <param name="body">The POST body, an <c>ObliviousDoHMessage</c>; <see langword="null" /> for a GET.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The response, or none and the reason the connection failed.</returns>
    public async ValueTask<ObliviousDohExchange> ExchangeAsync(Uri uri, byte[]? body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(uri);
        if (!SelectProxy(uri, out ProxyEndpoint? proxy, out _))
        {
            return new ObliviousDohExchange(null, ObliviousDohConnectFailure.Unreachable);
        }

        // The selector has applied the no-proxy list. -k holds for these connections, as for --doh-url's, so the route does not ignore it.
        ProxiedEndpointRoute route = ProxiedEndpointRoute.For(uri, proxy, noProxy: null);
        ConnectResult connected = await connector.ConnectAsync(route.Target with { IgnoresInsecure = false }, cancellationToken).ConfigureAwait(false);
        if (connected.Connection is not { } connection)
        {
            return new ObliviousDohExchange(null, IsCertificateProblem(connected.ExitCode) ? ObliviousDohConnectFailure.CertificateNotTrusted : ObliviousDohConnectFailure.Unreachable);
        }

        await using (connection.ConfigureAwait(false))
        {
            try
            {
                await connection.WriteAsync((byte[])[.. RequestHead(uri, body, route), .. body ?? []], cancellationToken).ConfigureAwait(false);
                await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
                (byte[]? response, bool closeNotified) = await ReadToCloseAsync(connection, cancellationToken).ConfigureAwait(false);
                return new ObliviousDohExchange(response is null ? null : ObliviousDohHttpResponseParser.Parse(response, closeNotified), ObliviousDohConnectFailure.None);
            }
            catch (IOException)
            {
                return new ObliviousDohExchange(null, ObliviousDohConnectFailure.None);
            }
        }
    }

    private static bool IsCertificateProblem(CurlExitCode exitCode) =>
        exitCode is CurlExitCode.PeerFailedVerification or CurlExitCode.SslCertProblem or CurlExitCode.SslIssuerError;

    /// <summary>Writes the request line and header fields.</summary>
    /// <param name="uri">The request's URL.</param>
    /// <param name="body">The POST body; <see langword="null" /> for a GET.</param>
    /// <param name="route">How the URL is reached: the request line's target, and any <c>Proxy-Authorization</c> a forwarded request carries.</param>
    /// <returns>The head's bytes, up to and including the empty line.</returns>
    internal static byte[] RequestHead(Uri uri, byte[]? body, ProxiedEndpointRoute route)
    {
        var head = new StringBuilder();
        head.Append(CultureInfo.InvariantCulture, $"{(body is null ? "GET" : "POST")} {route.RequestTarget} HTTP/1.1\r\nHost: {uri.Authority}\r\n");
        if (route.ProxyAuthorization is { } proxyAuthorization)
        {
            head.Append(CultureInfo.InvariantCulture, $"Proxy-Authorization: {proxyAuthorization}\r\n");
        }

        head.Append(body is null
            ? "Accept: */*\r\n"
            : string.Create(CultureInfo.InvariantCulture, $"Accept: {MessageMediaType}\r\nContent-Type: {MessageMediaType}\r\nContent-Length: {body.Length}\r\n"));
        head.Append("Connection: close\r\n\r\n");
        return Encoding.ASCII.GetBytes(head.ToString());
    }

    // The bytes up to the close, none when they pass the limit, and whether the close was one that marks their end:
    // a TLS connection that ends without close_notify may have been cut short.
    private static async ValueTask<(byte[]? Response, bool CloseNotified)> ReadToCloseAsync(IConnection connection, CancellationToken cancellationToken)
    {
        using var response = new MemoryStream();
        byte[] buffer = new byte[16384];
        int read;
        try
        {
            while ((read = await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                response.Write(buffer, 0, read);
                if (response.Length > MaximumResponseLength)
                {
                    return (null, false);
                }
            }
        }
        catch (MissingCloseNotifyException)
        {
            return (response.ToArray(), false);
        }

        return (response.ToArray(), true);
    }
}
