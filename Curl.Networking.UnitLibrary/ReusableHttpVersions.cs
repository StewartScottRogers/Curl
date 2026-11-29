namespace Curl.Networking;

/// <summary>
/// The HTTP versions a pooled TCP connection may speak for a <see cref="PoolingConnector" />'s
/// HTTP transfers to take it: curl 8.22.0 compares the version a connection speaks with the
/// versions the asking transfer allows, never the version options themselves, so
/// <c>--http1.0</c>, <c>--http1.1</c> and no version option share an HTTP/1.x connection
/// (ADR-1483).
/// </summary>
[Flags]
public enum ReusableHttpVersions
{
    /// <summary>A connection that speaks HTTP/1.x, as under <c>--http1.0</c> and <c>--http1.1</c>.</summary>
    Http1 = 1,

    /// <summary>A connection that speaks HTTP/2, as under <c>--http2-prior-knowledge</c>.</summary>
    Http2 = 2,

    /// <summary>A connection that speaks either.</summary>
    Any = Http1 | Http2,
}
