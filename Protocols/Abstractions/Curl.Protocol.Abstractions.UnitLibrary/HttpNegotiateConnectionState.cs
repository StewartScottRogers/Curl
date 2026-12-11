namespace Curl.Protocol.Abstractions;

/// <summary>
/// Where HTTP Negotiate authentication to the origin stands on one connection, curl 8.23.0's
/// <c>conn-&gt;http_negotiate_state</c> with the flags of its <c>negotiatedata</c>: a connection
/// keeps it across the requests and transfers it carries, and a new connection starts at
/// <see cref="HttpNegotiateStage.None" /> (BL-6730, ADR-1628).
/// </summary>
/// <remarks>
/// The HTTP handler reads and moves it (<c>lib/http_negotiate.c</c>'s <c>Curl_output_negotiate</c>
/// and <c>Curl_input_negotiate</c>, and <c>lib/http.c</c>); the connection only keeps it, through
/// <see cref="IConnection.NegotiateState" />.
/// </remarks>
public sealed class HttpNegotiateConnectionState
{
    /// <summary>Gets or sets the stage the connection's Negotiate exchange is at.</summary>
    public HttpNegotiateStage Stage { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the last challenge read carried a Negotiate
    /// token, curl's <c>havenegdata</c>.
    /// </summary>
    public bool HasNegotiateData { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the exchange took more than one request, a
    /// challenge's token answered, curl's <c>havemultiplerequests</c>.
    /// </summary>
    public bool HasMultipleRequests { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the authentication does not persist on the
    /// connection, so the next request starts a new context, curl's <c>noauthpersist</c>.
    /// </summary>
    public bool NoAuthPersist { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a <c>Persistent-Auth</c> header set
    /// <see cref="NoAuthPersist" />, curl's <c>havenoauthpersist</c>.
    /// </summary>
    public bool HasPersistentAuthHeader { get; set; }

    /// <summary>
    /// Starts the connection over at <see cref="HttpNegotiateStage.None" /> with every flag
    /// cleared, as curl's <c>http_auth_nego_reset</c> does with the context it cleans up.
    /// </summary>
    public void Reset()
    {
        Stage = HttpNegotiateStage.None;
        HasNegotiateData = false;
        HasMultipleRequests = false;
        NoAuthPersist = false;
        HasPersistentAuthHeader = false;
    }
}
