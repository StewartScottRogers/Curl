namespace Curl.Protocol.Abstractions;

/// <summary>
/// The <see cref="IOException" /> an <see cref="IConnection" /> through an HTTP/2 proxy tunnel throws when the
/// proxy ended the tunnel under the transfer: it reset the CONNECT stream, refused it with GOAWAY, or closed its
/// connection (STD-523, ADR-1686).
/// </summary>
/// <remarks>
/// curl fails such a transfer with exit 56 (<see cref="CurlExitCode.RecvError" />) whether it was reading or
/// sending, because it learns of the end by reading the proxy's connection; a TLS handshake inside the tunnel
/// fails with exit 35 and the same message.
/// </remarks>
/// <param name="curlMessage">
/// The message curl prints, such as <c>HTTP/2 stream 1 reset by server (error 0x8 CANCEL)</c>, or
/// <see langword="null" /> when curl words none and the protocol handler's own text stands.
/// </param>
public sealed class HttpProxyTunnelEndedException(string? curlMessage)
    : IOException(curlMessage ?? "The HTTP proxy closed the HTTP/2 tunnel.")
{
    /// <summary>Gets the message curl prints for the end, or <see langword="null" /> when it words none.</summary>
    public string? CurlMessage { get; } = curlMessage;
}
