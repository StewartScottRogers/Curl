namespace Curl.Mcp;

/// <summary>
/// What the <c>transfer</c> tool is asked to do (ADR-0548, ADR-0593): one request, described by
/// fields rather than a curl command line. Only <see cref="CaFile" /> names a local path, and
/// <see cref="McpTransferTool" /> confines it to <c>CURL_MCP_ROOT</c>; a <c>file:</c> URL is refused because it would reach local files.
/// </summary>
/// <param name="Url">The URL to transfer: absolute, with a scheme other than <c>file</c>.</param>
public sealed record McpTransferRequest(string Url)
{
    /// <summary>The request method, an HTTP token sent as given; for an <c>rtsp://</c> URL the RTSP request it names (ADR-1592). Default <c>GET</c>.</summary>
    public string Method { get; init; } = "GET";

    /// <summary>Extra request headers, in the order sent. Default none.</summary>
    public IReadOnlyList<McpTransferHeader> Headers { get; init; } = [];

    /// <summary>The request body. Default <see langword="null" />: none.</summary>
    public McpTransferBody? Body { get; init; }

    /// <summary>Whether redirects are followed, as <c>curl -L</c> follows them. Default <see langword="false" />.</summary>
    public bool FollowRedirects { get; init; }

    /// <summary>The longest the whole transfer may take, in seconds; zero or <see langword="null" /> never times out. Default <see langword="null" />.</summary>
    public double? TimeoutSeconds { get; init; }

    /// <summary>Whether the server's certificate goes unverified, as <c>curl -k</c> leaves it. Default <see langword="false" />.</summary>
    public bool Insecure { get; init; }

    /// <summary>The proxy to use, as <c>curl -x</c> takes it. Default <see langword="null" />: the environment's, as libcurl reads it.</summary>
    public string? Proxy { get; init; }

    /// <summary>The <c>User-Agent</c> header. Default <see langword="null" />: none is sent.</summary>
    public string? UserAgent { get; init; }

    /// <summary>The lowest TLS version to accept, as <c>curl --tlsv1.2</c> sets it: <c>1.0</c>, <c>1.1</c>, <c>1.2</c> or <c>1.3</c>. Default <see langword="null" />: libcurl's default.</summary>
    public string? MinTlsVersion { get; init; }

    /// <summary>The CA certificate file to verify the server with, as <c>curl --cacert</c> takes it; <see cref="McpTransferTool" /> confines it to <c>CURL_MCP_ROOT</c>. Default <see langword="null" />: the build's default store.</summary>
    public string? CaFile { get; init; }

    /// <summary>The proxy login, <c>user:password</c> as <c>curl --proxy-user</c> takes it. Default <see langword="null" />: none. The password is never logged or traced.</summary>
    public string? ProxyUser { get; init; }

    /// <summary>The CA certificate file to verify an HTTPS proxy with, as <c>curl --proxy-cacert</c> takes it; <see cref="McpTransferTool" /> confines it to <c>CURL_MCP_ROOT</c>. Default <see langword="null" />.</summary>
    public string? ProxyCaFile { get; init; }

    /// <summary>Host-to-address pins, each <c>host:port:address</c> as <c>curl --resolve</c> takes it. Default none.</summary>
    public IReadOnlyList<string> Resolve { get; init; } = [];

    /// <summary>The most response body bytes to return, 1 up to <see cref="McpResponseCap.CeilingMaxBytes" />. Default <see langword="null" />: the server's cap (1 MiB unless <c>CURL_MCP_MAX_RESPONSE_BYTES</c> sets another).</summary>
    public int? MaxBodyBytes { get; init; }
}
