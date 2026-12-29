using Curl.Extension.Composition;

namespace Curl.Api;

/// <summary>The URL schemes to which a request body is uploaded as <c>curl -T</c> uploads it (ADR-1316, ADR-2033).</summary>
internal static class UploadSchemes
{
    private static readonly string[] Schemes = ["ftp", "ftps", "sftp", "scp", "smb", "smbs", "smtp", "smtps", "imap", "imaps", "tftp", "telnet", "s3", "az", "abfs", "abfss", "gs", "oci", "kafka", "kafkas", "grpc", "grpcs", "signalr", "signalrs", "amqp", "amqps", "amqp1", "amqp1s", "mqtt5", "mqtt5s", "mqtt5+ws", "stomp", "stomps", "nats", "natss", "redis", "rediss", "xmpp", "xmpps"];

    // Extension schemes that take -d and -T: a PUT body is an upload, a POST body is -d data (ADR-2033).
    private static readonly string[] PutOnlySchemes = ["coap", "coaps", "memcached", "memcacheds", "socketio", "socketios", "syslog", "syslogs", "webtransport"];

    /// <summary>Whether a body sent to <paramref name="url"/> is an upload rather than HTTP post fields.</summary>
    /// <param name="url">The request's URL.</param>
    /// <returns><see langword="true"/> when the scheme is one curl uploads to with <c>-T</c>.</returns>
    public static bool UploadsWithBody(string url) => HasScheme(Schemes, url);

    /// <summary>
    /// Whether a <c>PUT</c> body for <paramref name="url"/> that <see cref="UploadsWithBody"/> does not already upload is
    /// an upload: for every scheme but an extension's that takes only <c>-d</c> (ADR-2033).
    /// </summary>
    /// <param name="url">The request's URL.</param>
    /// <returns><see langword="true"/> for curl's own schemes and for an extension's that takes <c>-T</c>.</returns>
    public static bool UploadsWithPut(string url) => !ServedByExtension(url) || HasScheme(PutOnlySchemes, url);

    /// <summary>
    /// Whether an extension serves the scheme of <paramref name="url"/>. A body for such a URL that is not an upload
    /// is <c>-d</c> data whatever the method, as the console sends it (ADR-1336).
    /// </summary>
    /// <param name="url">The request's URL.</param>
    /// <returns><see langword="true"/> when the scheme is one an extension registers.</returns>
    public static bool ServedByExtension(string url) => HasScheme(ExtensionSchemes, url);

    private static readonly IReadOnlyList<string> ExtensionSchemes = ExtensionListing.Schemes(_ => null);

    private static bool HasScheme(IEnumerable<string> schemes, string url)
    {
        int colon = url.IndexOf(':', StringComparison.Ordinal);
        return colon > 0 && schemes.Contains(url[..colon], StringComparer.OrdinalIgnoreCase);
    }
}
