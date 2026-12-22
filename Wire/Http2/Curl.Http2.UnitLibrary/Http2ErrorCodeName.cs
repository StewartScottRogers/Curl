namespace Curl.Http2;

/// <summary>
/// Names HTTP/2 error codes as nghttp2's <c>nghttp2_http2_strerror</c> does, which is how curl prints them.
/// </summary>
public static class Http2ErrorCodeName
{
    private static readonly string[] Names =
    [
        "NO_ERROR", "PROTOCOL_ERROR", "INTERNAL_ERROR", "FLOW_CONTROL_ERROR", "SETTINGS_TIMEOUT",
        "STREAM_CLOSED", "FRAME_SIZE_ERROR", "REFUSED_STREAM", "CANCEL", "COMPRESSION_ERROR",
        "CONNECT_ERROR", "ENHANCE_YOUR_CALM", "INADEQUATE_SECURITY", "HTTP_1_1_REQUIRED",
    ];

    /// <summary>Gives the name of <paramref name="errorCode" />.</summary>
    /// <param name="errorCode">The error code of a RST_STREAM or GOAWAY.</param>
    /// <returns>The name, such as <c>REFUSED_STREAM</c>; <c>unknown</c> for a code RFC 9113 does not list.</returns>
    public static string Of(Http2ErrorCode errorCode) => (uint)errorCode < Names.Length ? Names[(uint)errorCode] : "unknown";
}
