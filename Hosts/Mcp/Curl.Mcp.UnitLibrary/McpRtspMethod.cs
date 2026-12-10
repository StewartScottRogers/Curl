using System.Collections.Frozen;
using Curl.Api.Options.Protocols;

namespace Curl.Mcp;

/// <summary>
/// How the <c>transfer</c> tool reads its <c>method</c> for an <c>rtsp://</c> URL (ADR-1592): libcurl picks an
/// RTSP request with <c>CURLOPT_RTSP_REQUEST</c>, not with the custom method string that sets an HTTP
/// method, so a method naming an RTSP request is mapped to that option. <c>GET</c>, the tool's default when
/// <c>method</c> is omitted, stays the <c>OPTIONS *</c> an RTSP URL has always sent.
/// </summary>
public static class McpRtspMethod
{
    /// <summary>The methods the tool sends over RTSP, in the order its error text lists them.</summary>
    public const string SendableMethods = "OPTIONS, DESCRIBE, ANNOUNCE, SETUP, GET_PARAMETER and SET_PARAMETER";

    /// <summary>The methods that need the session ID a reply to <c>SETUP</c> gave an earlier request, which one call cannot hold.</summary>
    public const string SessionMethods = "PLAY, PAUSE, TEARDOWN and RECORD";

    /// <summary>Whether <paramref name="url" /> names the <c>rtsp</c> scheme, in any letter case.</summary>
    /// <param name="url">The request's URL.</param>
    /// <returns><see langword="true" /> for an <c>rtsp://</c> URL.</returns>
    public static bool IsRtspUrl(string url) => url.StartsWith("rtsp://", StringComparison.OrdinalIgnoreCase);

    /// <summary>The RTSP request <paramref name="method" /> names for a transfer, or <see langword="null" /> when the tool cannot send it.</summary>
    /// <param name="method">The request's method, e.g. <c>DESCRIBE</c>.</param>
    /// <returns>The request to set as <c>CURLOPT_RTSP_REQUEST</c>; <see langword="null" /> for a method that is not sendable over RTSP.</returns>
    public static RtspRequest? RequestOf(string method) => Requests.TryGetValue(method, out RtspRequest request) ? request : null;

    private static readonly FrozenDictionary<string, RtspRequest> Requests = new Dictionary<string, RtspRequest>
    {
        ["GET"] = RtspRequest.Options,
        ["OPTIONS"] = RtspRequest.Options,
        ["DESCRIBE"] = RtspRequest.Describe,
        ["ANNOUNCE"] = RtspRequest.Announce,
        ["SETUP"] = RtspRequest.Setup,
        ["GET_PARAMETER"] = RtspRequest.GetParameter,
        ["SET_PARAMETER"] = RtspRequest.SetParameter,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Whether <paramref name="method" /> is an RTSP request that needs a session ID the tool has no field for.</summary>
    /// <param name="method">The request's method.</param>
    /// <returns><see langword="true" /> for <c>PLAY</c>, <c>PAUSE</c>, <c>TEARDOWN</c> and <c>RECORD</c>.</returns>
    public static bool NeedsSession(string method) => method is "PLAY" or "PAUSE" or "TEARDOWN" or "RECORD";

    /// <summary>The tool error for a method an <c>rtsp://</c> URL cannot send, or <see langword="null" /> when it can.</summary>
    /// <param name="method">The request's method.</param>
    /// <returns>The failure naming <c>method</c>, or <see langword="null" />.</returns>
    public static McpToolFailure? Check(string method)
    {
        if (RequestOf(method) is not null)
        {
            return null;
        }

        return NeedsSession(method)
            ? McpToolFailure.InvalidRequest("method", $"'{method}' needs the session ID a reply to SETUP gave, which a single transfer call cannot carry; {SessionMethods} are not sent.")
            : McpToolFailure.InvalidRequest("method", $"'{method}' is not an RTSP request this tool sends for an rtsp:// URL; use {SendableMethods}.");
    }
}
