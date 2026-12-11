using System.Text;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.OAuth2.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.OAuth2.Http;

/// <summary>Writes the HTTP/1.1 bytes of a form POST to a token or device authorization endpoint (RFC 9112 §3, RFC 6749 §4.4.2).</summary>
internal static class OAuth2HttpRequestWriter
{
    /// <summary>Writes the request line, the fields and the body.</summary>
    /// <param name="endpoint">The endpoint, an absolute <c>http</c> or <c>https</c> URL.</param>
    /// <param name="route">
    /// How the endpoint is reached: the request line's target, and the <c>Proxy-Authorization</c> a request forwarded
    /// to a proxy carries (ADR-1614).
    /// </param>
    /// <param name="request">The form body and the <c>Authorization</c> value.</param>
    /// <returns>
    /// The bytes: <c>POST</c> to the route's request target, <c>Host</c>, any <c>Proxy-Authorization</c>,
    /// <c>Accept: application/json</c>, the form <c>Content-Type</c>, any <c>Authorization</c> and <c>DPoP</c>,
    /// <c>Content-Length</c> and <c>Connection: close</c>, then the body.
    /// </returns>
    public static byte[] Write(Uri endpoint, ProxiedEndpointRoute route, OAuth2FormRequest request)
    {
        var body = Encoding.UTF8.GetBytes(request.Body);
        var head = new StringBuilder()
            .Append("POST ").Append(route.RequestTarget).Append(" HTTP/1.1\r\n")
            .Append("Host: ").Append(HostField(endpoint)).Append("\r\n");
        AppendIfGiven(head, "Proxy-Authorization", route.ProxyAuthorization);
        head.Append("Accept: application/json\r\n")
            .Append("Content-Type: ").Append(OAuth2FormRequest.ContentType).Append("\r\n");
        AppendIfGiven(head, "Authorization", request.Authorization);
        AppendIfGiven(head, "DPoP", request.DpopProof);

        head.Append("Content-Length: ").Append(body.Length).Append("\r\n")
            .Append("Connection: close\r\n\r\n");
        return [.. Encoding.Latin1.GetBytes(head.ToString()), .. body];
    }

    private static void AppendIfGiven(StringBuilder head, string name, string? value)
    {
        if (value is not null)
        {
            head.Append(name).Append(": ").Append(RequireNoLineBreak(name, value)).Append("\r\n");
        }
    }

    private static string HostField(Uri endpoint)
    {
        var host = endpoint.HostNameType == UriHostNameType.IPv6 ? $"[{endpoint.IdnHost}]" : endpoint.IdnHost;
        return endpoint.IsDefaultPort ? host : $"{host}:{endpoint.Port}";
    }

    private static string RequireNoLineBreak(string name, string value) =>
        value.AsSpan().IndexOfAny('\r', '\n') < 0
            ? value
            : throw new OAuth2HttpException(
                OAuth2HttpFailure.InvalidRequestField, CurlExitCode.BadFunctionArgument, $"The {name} value holds a CR or LF.");
}
