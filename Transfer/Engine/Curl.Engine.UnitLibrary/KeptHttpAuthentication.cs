using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Engine;

/// <summary>
/// The HTTP authentication state an easy handle keeps from one perform to the next, as libcurl 8.24.0 keeps its Digest state and
/// picked scheme on the handle (ADR-0692, ADR-0699): the curl tool performs each <c>--retry</c> attempt on the same handle.
/// </summary>
internal sealed record KeptHttpAuthentication
{
    /// <summary>Gets the state of a handle that has performed nothing.</summary>
    internal static KeptHttpAuthentication None { get; } = new();

    /// <summary>Gets the <c>WWW-Authenticate</c> values of the 401 that ended the last perform; empty after any other outcome.</summary>
    internal IReadOnlyList<string> DigestChallenges { get; init; } = [];

    /// <summary>Gets a value indicating whether the last perform ended with Digest still marked available (<see cref="TransferReport.DigestStaysAvailable" />).</summary>
    internal bool DigestStaysAvailable { get; init; }

    /// <summary>Gets the scheme the last perform's server picked (<see cref="TransferReport.AuthSchemePicked" />).</summary>
    internal HttpAuthSchemes SchemePicked { get; init; }

    /// <summary>
    /// Gets the Digest <c>Authorization</c> value the last perform sent, whose nonce the next one counts on; <see langword="null" />
    /// for none and after a final 401, whose <see cref="DigestChallenges" /> are answered instead.
    /// </summary>
    internal string? DigestAuthorization { get; init; }

    /// <summary>Gets the Digest <c>Proxy-Authorization</c> value the last perform sent, or <see langword="null" />.</summary>
    internal string? ProxyDigestAuthorization { get; init; }

    /// <summary>Gives the state without what only the last perform's origin may be sent.</summary>
    /// <returns>The picked scheme and the proxy's Digest value alone.</returns>
    internal KeptHttpAuthentication ForAnotherOrigin() =>
        this with { DigestChallenges = [], DigestStaysAvailable = false, DigestAuthorization = null };

    /// <summary>Gives <paramref name="options" /> with this state for the perform's first request.</summary>
    /// <param name="options">The perform's HTTP options.</param>
    /// <returns>The options that carry this state.</returns>
    internal HttpRequestOptions ApplyTo(HttpRequestOptions options) => options with
    {
        KeptDigestChallenges = DigestChallenges,
        DigestStaysAvailable = DigestStaysAvailable,
        AuthSchemePicked = SchemePicked,
        KeptDigestAuthorization = DigestAuthorization,
        KeptProxyDigestAuthorization = ProxyDigestAuthorization,
    };
}
