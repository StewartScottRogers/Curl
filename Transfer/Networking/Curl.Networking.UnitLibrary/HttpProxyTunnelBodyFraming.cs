namespace Curl.Networking;

/// <summary>
/// Collects the fields of a non-2xx CONNECT reply that say how its body ends, as curl 8.24.0's
/// <c>lib/cf-h1-proxy.c</c> does: a <c>Content-Length</c> frames the body until a
/// <c>Transfer-Encoding</c> field is read, after which the latest <c>Transfer-Encoding</c> decides
/// whether the body is chunked, and a body whose final coding is not chunked ends only when the
/// proxy closes the connection.
/// </summary>
internal sealed class HttpProxyTunnelBodyFraming
{
    private bool _hasTransferEncoding;
    private bool _hasContentLength;

    /// <summary>
    /// Gets the body's length from the <c>Content-Length</c> read before any <c>Transfer-Encoding</c>, else 0.
    /// </summary>
    public long ContentLength { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the reply says where its body ends: a <c>Content-Length</c>,
    /// of 0 too, or a chunked <c>Transfer-Encoding</c>.
    /// </summary>
    public bool HasBodyLength => IsChunked || _hasContentLength;

    /// <summary>
    /// Gets a value indicating whether the latest <c>Transfer-Encoding</c> names <c>chunked</c>.
    /// </summary>
    public bool IsChunked { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the body's end is known, so another CONNECT can follow on the
    /// connection once it is read: no <c>Transfer-Encoding</c> was read, or its latest value is chunked.
    /// </summary>
    public bool EndsWithoutClosing => !_hasTransferEncoding || IsChunked;

    /// <summary>
    /// Takes a <c>Content-Length</c> value; one that follows a <c>Transfer-Encoding</c> is not read.
    /// </summary>
    /// <param name="value">The field's value without the blanks around it.</param>
    /// <returns><see langword="false" /> when the value is read and is no number.</returns>
    public bool TryAddContentLength(string value)
    {
        if (_hasTransferEncoding)
        {
            return true;
        }

        if (HttpProxyTunnel.ContentLengthOf(value) is not { } length)
        {
            return false;
        }

        ContentLength = length;
        _hasContentLength = true;
        return true;
    }

    /// <summary>
    /// Takes a <c>Transfer-Encoding</c> value, which drops the length read so far.
    /// </summary>
    /// <param name="value">The field's value without the blanks around it.</param>
    /// <param name="appliesToStatus">
    /// <see langword="false" /> for a <c>2xx</c> reply, whose framing fields curl ignores.
    /// </param>
    public void AddTransferEncoding(string value, bool appliesToStatus)
    {
        if (!appliesToStatus)
        {
            return;
        }

        _hasTransferEncoding = true;
        ContentLength = 0;
        _hasContentLength = false;
        IsChunked = HttpProxyTunnel.HasToken(value, "chunked");
    }
}
