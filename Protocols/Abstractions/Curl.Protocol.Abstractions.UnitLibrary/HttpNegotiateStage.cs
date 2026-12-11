namespace Curl.Protocol.Abstractions;

/// <summary>
/// The stages of HTTP Negotiate authentication on a connection
/// (<see cref="HttpNegotiateConnectionState.Stage" />), curl 8.23.0's <c>CURL_NEGO_AUTH_*</c>
/// values that change what it writes and sends.
/// </summary>
public enum HttpNegotiateStage
{
    /// <summary>No exchange has started on the connection, curl's <c>CURL_NEGO_AUTH_NONE</c>.</summary>
    None,

    /// <summary>A request carried a Negotiate token, curl's <c>CURL_NEGO_AUTH_DONE</c>.</summary>
    Done,

    /// <summary>A 401 challenged with Negotiate and the client read it, curl's <c>CURL_NEGO_AUTH_RECV</c>.</summary>
    Received,

    /// <summary>A response other than 401 followed a request that carried a token, curl's <c>CURL_NEGO_AUTH_SUCC</c>.</summary>
    Succeeded,
}
