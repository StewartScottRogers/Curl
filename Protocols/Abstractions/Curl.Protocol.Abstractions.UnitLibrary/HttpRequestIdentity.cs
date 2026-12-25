namespace Curl.Protocol.Abstractions;

/// <summary>
/// Who an HTTP request acts as at the origin: every credential value it may be answered with, compared by
/// value. A connection that NTLM or Negotiate authenticated serves only requests of the identity it was
/// authenticated for, as curl 8.24.0 compares a transfer's credentials with the connection's (STD-520, ADR-1677).
/// </summary>
/// <param name="UserName">The credential's user name, or <see langword="null" /> without a credential, which differs from an empty one.</param>
/// <param name="Password">The credential's password, or <see langword="null" /> without a credential.</param>
/// <param name="Domain">The credential's domain, or <see langword="null" /> without a credential.</param>
/// <param name="BearerToken">The <c>--oauth2-bearer</c> token, or <see langword="null" />.</param>
/// <param name="ServiceName">The <c>--service-name</c>, or <see langword="null" />.</param>
/// <param name="SaslAuthorizationIdentity">The <c>--sasl-authzid</c>, or <see langword="null" />.</param>
public sealed record HttpRequestIdentity(
    string? UserName,
    string? Password,
    string? Domain,
    string? BearerToken = null,
    string? ServiceName = null,
    string? SaslAuthorizationIdentity = null)
{
    /// <summary>Gives the type's name alone, so no credential reaches a log or a message.</summary>
    /// <returns><c>HttpRequestIdentity</c>.</returns>
    public override string ToString() => nameof(HttpRequestIdentity);
}
