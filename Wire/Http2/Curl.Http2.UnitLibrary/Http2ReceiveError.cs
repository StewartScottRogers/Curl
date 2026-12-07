namespace Curl.Http2;

/// <summary>
/// The errors nghttp2's <c>nghttp2_session_mem_recv</c> returns for a peer that floods the session,
/// which curl 8.23.0 reports as <c>nghttp2 recv error &lt;code&gt;: &lt;text&gt;</c> with exit 56.
/// </summary>
public enum Http2ReceiveError
{
    /// <summary>The violation is not one nghttp2's receive function fails on.</summary>
    None,

    /// <summary><c>NGHTTP2_ERR_FLOODED</c> (-904): too many acknowledgements waiting to be sent.</summary>
    Flooded,

    /// <summary><c>NGHTTP2_ERR_TOO_MANY_CONTINUATIONS</c> (-905): a header block took too many CONTINUATION frames.</summary>
    TooManyContinuations,
}
