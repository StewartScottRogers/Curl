using Curl.Extension.OAuth2.Cache;
using Curl.Extension.OAuth2.Wire;

namespace Curl.Extension.OAuth2.Flows;

/// <summary>What every flow asks the token endpoint for: the endpoint, the client and the scope (RFC 6749 §3.2, §3.3).</summary>
/// <param name="TokenEndpoint">The token endpoint.</param>
/// <param name="Client">The client and how it authenticates.</param>
/// <param name="Scope">The scope asked for, or <see langword="null"/> to ask for none.</param>
public sealed record OAuth2FlowRequest(Uri TokenEndpoint, OAuth2Client Client, string? Scope)
{
    /// <summary>Gets the key the token this request gets is cached under (ADR-1034).</summary>
    public OAuth2TokenCacheKey CacheKey => new(TokenEndpoint, Client.ClientId, Scope) { Grant = Grant, DpopKeyThumbprint = DpopKeyThumbprint };

    /// <summary>
    /// Gets the grant the token is got by, or <see langword="null"/> for none, which keys the cache apart from every grant: a token
    /// a user delegated is never given for an application one, nor the reverse (EXT-190).
    /// </summary>
    public string? Grant { get; init; }

    /// <summary>Gets the JWK thumbprint of the DPoP key the token is to be bound to, or <see langword="null"/> for none.</summary>
    public string? DpopKeyThumbprint { get; init; }
}
