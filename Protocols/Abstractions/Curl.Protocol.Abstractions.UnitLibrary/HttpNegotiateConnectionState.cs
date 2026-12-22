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
    /// Gets or sets a value indicating whether the connection must not carry another request,
    /// curl 8.24.0's <c>connclose</c> in <c>http_auth_nego_fail</c>: Negotiate failed after a token
    /// was sent, so the server may regard the connection itself as authenticated whatever it
    /// answered. <see cref="Reset" /> leaves it set, as the connection is closed all the same.
    /// </summary>
    public bool ClosesConnection { get; set; }

    /// <summary>The <c>-v</c> line curl 8.24.0 writes when Negotiate fails on a connection that already sent a token.</summary>
    public const string FailedAfterTokenLine = "Negotiate failed after a token was sent, closing connection";

    /// <summary>
    /// Fails the connection's Negotiate exchange as curl 8.24.0's <c>http_auth_nego_fail</c> does
    /// once a token was sent: writes <see cref="FailedAfterTokenLine" /> to <paramref name="events" />,
    /// sets <see cref="ClosesConnection" /> and starts the exchange over (<see cref="Reset" />).
    /// </summary>
    /// <param name="events">Where the line goes.</param>
    public void FailAfterTokenSent(ITransferEvents events)
    {
        ArgumentNullException.ThrowIfNull(events);
        events.ReportInfo(FailedAfterTokenLine);
        ClosesConnection = true;
        Reset();
    }

    /// <summary>
    /// Gets the token of the Negotiate challenge in a <c>WWW-Authenticate</c> or
    /// <c>Proxy-Authenticate</c> value, read as curl 8.24.0's <c>Curl_http_input_auth</c> reads it: the
    /// value is split at every comma, quoted or not, and the first element whose scheme is
    /// <c>Negotiate</c>, in any case, followed by no letter or digit, is the challenge.
    /// </summary>
    /// <param name="headerValue">The header value, without the header's name.</param>
    /// <returns>
    /// The text after <c>Negotiate</c> in that element, trimmed; empty for a bare <c>Negotiate</c>;
    /// <see langword="null" /> when the value offers no Negotiate.
    /// </returns>
    public static string? NegotiateTokenIn(string headerValue)
    {
        ArgumentNullException.ThrowIfNull(headerValue);
        const string Scheme = "Negotiate";
        foreach (string element in headerValue.Split(','))
        {
            string challenge = element.Trim();
            if (challenge.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase)
                && (challenge.Length == Scheme.Length || !char.IsAsciiLetterOrDigit(challenge[Scheme.Length])))
            {
                return challenge[Scheme.Length..].Trim();
            }
        }

        return null;
    }

    /// <summary>
    /// Starts the connection over at <see cref="HttpNegotiateStage.None" /> with every flag
    /// cleared, as curl's <c>http_auth_nego_reset</c> does with the context it cleans up.
    /// <see cref="ClosesConnection" /> stays as it is.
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
