using Curl.Api.Options;
using Curl.Api.Options.Behaviour;
using Curl.Api.Options.Http;
using Curl.Api.Options.Network;
using Curl.Api.Options.Proxy;
using Curl.Api.Options.Protocols;
using Curl.Api.Options.Tls;

namespace Curl.Mcp;

/// <summary>
/// Turns a checked <see cref="McpTransferRequest" /> into the <see cref="EasyOptions" /> of one easy
/// handle (ADR-0593), setting only the options its fields name and leaving every other at libcurl's
/// default. The method is set as <c>curl -X</c>, <c>-d</c> and <c>-I</c> set it: <c>GET</c> with no
/// body sets nothing, <c>HEAD</c> sets <c>CURLOPT_NOBODY</c>, a body or <c>POST</c> sets
/// <c>CURLOPT_POST</c> and <c>CURLOPT_POSTFIELDS</c>, and any other method, or <c>GET</c> with a
/// body, is <c>CURLOPT_CUSTOMREQUEST</c>. For an <c>rtsp://</c> URL the method is instead the
/// <c>CURLOPT_RTSP_REQUEST</c> (ADR-1592).
/// </summary>
public static class McpTransferOptions
{
    /// <summary>The options <paramref name="request" /> asks for; the callbacks are left unset.</summary>
    /// <param name="request">A request <see cref="McpTransferRequestCheck" /> found valid.</param>
    /// <param name="body">The body's bytes, as the check decoded them; <see langword="null" /> for none.</param>
    /// <returns>The handle's options.</returns>
    /// <param name="caFilePath">The resolved CA file inside <c>CURL_MCP_ROOT</c>; <see langword="null" /> for none.</param>
    /// <param name="proxyCaFilePath">The resolved proxy CA file inside <c>CURL_MCP_ROOT</c>; <see langword="null" /> for none.</param>
    public static EasyOptions Build(McpTransferRequest request, byte[]? body, string? caFilePath = null, string? proxyCaFilePath = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        EasyOptions defaults = new();
        return defaults with
        {
            Network = defaults.Network with { Url = request.Url, Resolve = request.Resolve.Count == 0 ? defaults.Network.Resolve : [.. request.Resolve] },
            Transfer = Transfer(defaults.Transfer, request, body),
            Http = Http(defaults.Http, request, body),
            Tls = Tls(defaults.Tls, request, caFilePath) with
            {
                Proxy = defaults.Tls.Proxy with { CertificateAuthorityFile = proxyCaFilePath },
            },
            Authentication = defaults.Authentication with { ProxyUserPassword = request.ProxyUser },
            Proxy = defaults.Proxy with { Proxy = request.Proxy },
            Protocols = Protocols(defaults.Protocols, request),
        };
    }

    /// <summary>For an <c>rtsp://</c> URL, <c>CURLOPT_RTSP_REQUEST</c> from the method and, but for <c>OPTIONS</c>, <c>CURLOPT_RTSP_STREAM_URI</c> as the URL (ADR-1592); otherwise the defaults.</summary>
    private static EasyProtocolOptions Protocols(EasyProtocolOptions defaults, McpTransferRequest request)
    {
        if (!McpRtspMethod.IsRtspUrl(request.Url))
        {
            return defaults;
        }

        RtspRequest rtspRequest = McpRtspMethod.RequestOf(request.Method) ?? RtspRequest.Options;
        return defaults with
        {
            Rtsp = defaults.Rtsp with
            {
                Request = rtspRequest,
                StreamUri = rtspRequest == RtspRequest.Options ? defaults.Rtsp.StreamUri : request.Url,
            },
        };
    }

    private static EasyTransferOptions Transfer(EasyTransferOptions defaults, McpTransferRequest request, byte[]? body) =>
        defaults with
        {
            CustomRequest = McpRtspMethod.IsRtspUrl(request.Url) ? null : CustomRequest(request.Method, body),
            NoBody = request.Method == "HEAD",
            Timeout = TimeSpan.FromSeconds(request.TimeoutSeconds ?? 0),
        };

    /// <summary>The <c>CURLOPT_CUSTOMREQUEST</c> text: none for <c>HEAD</c> (<c>NOBODY</c>), <c>POST</c> (<c>POST</c>) and a bodiless <c>GET</c>, the method as given otherwise.</summary>
    private static string? CustomRequest(string method, byte[]? body) => method switch
    {
        "HEAD" or "POST" => null,
        "GET" when body is null => null,
        _ => method,
    };

    private static EasyHttpOptions Http(EasyHttpOptions defaults, McpTransferRequest request, byte[]? body)
    {
        bool post = body is not null || request.Method == "POST";
        return defaults with
        {
            HttpHeaders = [.. request.Headers.Select(HeaderLine)],
            UserAgent = request.UserAgent,
            FollowLocation = request.FollowRedirects ? FollowLocation.All : FollowLocation.None,
            Post = post,
            PostFields = post ? new ReadOnlyMemory<byte>(body ?? []) : (ReadOnlyMemory<byte>?)null,
        };
    }

    /// <summary>
    /// The <c>CURLOPT_HTTPHEADER</c> line for <paramref name="header" />: <c>Name: value</c>; for an empty
    /// value <c>Name:</c>, which libcurl reads as removing the header, as <c>curl -H "Name:"</c> does, or
    /// <c>Name;</c> when <see cref="McpTransferHeader.SendEmpty" /> asks for it sent empty.
    /// </summary>
    private static string HeaderLine(McpTransferHeader header)
    {
        string value = header.Value.Trim();
        if (value.Length != 0)
        {
            return $"{header.Name}: {value}";
        }

        return header.SendEmpty ? $"{header.Name};" : $"{header.Name}:";
    }

    /// <summary>
    /// Turns off peer and host verification for an insecure request, as <c>curl -k</c> does, sets the
    /// lowest TLS version as <c>--tlsv1.x</c> does and the CA file as <c>--cacert</c> does; otherwise leaves libcurl's defaults.
    /// </summary>
    private static EasyTlsOptions Tls(EasyTlsOptions defaults, McpTransferRequest request, string? caFilePath)
    {
        TlsPeerOptions origin = defaults.Origin with
        {
            SslVersion = request.MinTlsVersion switch
            {
                "1.0" => SslVersion.Tls10,
                "1.1" => SslVersion.Tls11,
                "1.2" => SslVersion.Tls12,
                "1.3" => SslVersion.Tls13,
                _ => SslVersion.Default,
            },
            CertificateAuthorityFile = caFilePath,
        };
        return defaults with
        {
            Origin = request.Insecure ? origin with { VerifyPeer = false, VerifyHost = false } : origin,
        };
    }
}
