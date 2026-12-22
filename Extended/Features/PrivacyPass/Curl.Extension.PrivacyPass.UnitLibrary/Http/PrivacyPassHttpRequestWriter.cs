using System.Text;
using Curl.Extension.Abstractions.Connection;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.PrivacyPass.Http;

/// <summary>Writes the HTTP/1.1 bytes of an <see cref="PrivacyPassHttpRequest"/> (RFC 9112 §3).</summary>
internal static class PrivacyPassHttpRequestWriter
{
    /// <summary>Writes the request line, the fields and the body.</summary>
    /// <param name="request">The request.</param>
    /// <param name="route">How the URL is reached: the request line's target, and any <c>Proxy-Authorization</c> a forwarded request carries.</param>
    /// <returns>
    /// The bytes: the method and the route's request target, <c>Host</c>, any <c>Proxy-Authorization</c>, the request's own fields, <c>Content-Length</c> when it
    /// has a body, and <c>Connection: close</c>, then the body.
    /// </returns>
    public static byte[] Write(PrivacyPassHttpRequest request, ProxiedEndpointRoute route)
    {
        var head = new StringBuilder()
            .Append(RequireToken(request.Method)).Append(' ').Append(route.RequestTarget).Append(" HTTP/1.1\r\n")
            .Append("Host: ").Append(HostField(request.Url)).Append("\r\n");
        if (route.ProxyAuthorization is not null)
        {
            head.Append("Proxy-Authorization: ").Append(route.ProxyAuthorization).Append("\r\n");
        }

        foreach (var (name, value) in request.Headers)
        {
            head.Append(RequireToken(name)).Append(": ").Append(RequireNoLineBreak(name, value)).Append("\r\n");
        }

        if (request.Body is not null)
        {
            head.Append("Content-Length: ").Append(request.Body.Length).Append("\r\n");
        }

        head.Append("Connection: close\r\n\r\n");
        return [.. Encoding.Latin1.GetBytes(head.ToString()), .. request.Body ?? []];
    }

    private static string HostField(Uri url)
    {
        var host = url.HostNameType == UriHostNameType.IPv6 ? $"[{url.IdnHost}]" : url.IdnHost;
        return url.IsDefaultPort ? host : $"{host}:{url.Port}";
    }

    // RFC 9110 §5.6.2: a method and a field name are tokens, so neither may be empty or hold a space, a colon or a line break.
    private static string RequireToken(string value) =>
        value.Length > 0 && value.AsSpan().IndexOfAny(" \t\r\n:") < 0
            ? value
            : throw InvalidField($"\"{value}\" is not an HTTP token.");

    private static string RequireNoLineBreak(string name, string value) =>
        value.AsSpan().IndexOfAny('\r', '\n') < 0 ? value : throw InvalidField($"The {name} value holds a CR or LF.");

    private static PrivacyPassHttpException InvalidField(string message) =>
        new(PrivacyPassHttpFailure.InvalidRequestField, CurlExitCode.BadFunctionArgument, message);
}
