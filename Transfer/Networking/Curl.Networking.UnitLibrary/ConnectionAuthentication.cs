using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The identity a pooled connection was authenticated for at the origin, and the scheme that tied it to the
/// connection (<see cref="IConnection.MarkAuthenticatedAs" />, STD-520, ADR-1677).
/// </summary>
/// <param name="Identity">Whose requests the connection carries.</param>
/// <param name="Scheme"><see cref="HttpAuthSchemes.Negotiate" /> or <see cref="HttpAuthSchemes.Ntlm" />.</param>
internal sealed record ConnectionAuthentication(HttpRequestIdentity Identity, HttpAuthSchemes Scheme)
{
    /// <summary>
    /// Tells whether a transfer to <paramref name="target" /> may use the connection: it acts as the same
    /// identity and, when Negotiate authenticated the connection, may itself be answered with Negotiate.
    /// </summary>
    /// <param name="target">The target a connection is asked for.</param>
    /// <returns><see langword="true" /> when it may.</returns>
    public bool Serves(ConnectTarget target) =>
        Identity.Equals(target.RequestIdentity)
            && (Scheme != HttpAuthSchemes.Negotiate || target.AllowsNegotiate);
}
