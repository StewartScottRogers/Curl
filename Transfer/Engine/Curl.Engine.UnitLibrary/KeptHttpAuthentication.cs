using Curl.Api.Options;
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

    /// <summary>
    /// Gets the <c>WWW-Authenticate</c> values of the 401 that ended the last perform, for the next one to answer; empty after any other
    /// outcome, and after a Digest challenge that left the sent answer's nonce standing (BL-7596).
    /// </summary>
    internal IReadOnlyList<string> DigestChallenges { get; init; } = [];

    /// <summary>Gets a value indicating whether the last perform ended with Digest still marked available (<see cref="TransferReport.DigestStaysAvailable" />).</summary>
    internal bool DigestStaysAvailable { get; init; }

    /// <summary>Gets the scheme the last perform's server picked (<see cref="TransferReport.AuthSchemePicked" />).</summary>
    internal HttpAuthSchemes SchemePicked { get; init; }

    /// <summary>
    /// Gets the Digest <c>Authorization</c> value the last perform sent, whose nonce the next one counts on; <see langword="null" />
    /// for none and after a final 401 whose <see cref="DigestChallenges" /> are answered instead: one that did not leave the sent nonce standing (BL-7596).
    /// </summary>
    internal string? DigestAuthorization { get; init; }

    /// <summary>Gets the Digest <c>Proxy-Authorization</c> value the last perform sent, or <see langword="null" />.</summary>
    internal string? ProxyDigestAuthorization { get; init; }

    /// <summary>Gets the challenges the last perform could not answer at its forward proxy (<see cref="TransferReport.ProxyChallengesLeftUnanswered" />), or <see langword="null" />.</summary>
    internal UnansweredProxyChallenges? ProxyChallenges { get; init; }

    /// <summary>Gets the scheme the last perform's forward proxy picked (<see cref="TransferReport.ProxyAuthSchemePicked" />).</summary>
    internal HttpAuthSchemes ProxySchemePicked { get; init; }

    /// <summary>Gets a value indicating whether the last perform ended holding a Digest nonce of its server (<see cref="TransferReport.HoldsDigestNonce" />).</summary>
    internal bool HoldsDigestNonce { get; init; }

    /// <summary>Gets a value indicating whether the last perform ended holding a Digest nonce of its forward proxy (<see cref="TransferReport.HoldsProxyDigestNonce" />).</summary>
    internal bool HoldsProxyDigestNonce { get; init; }

    /// <summary>Gets a value indicating whether the last perform ended with its forward proxy refusing a Digest answer (<see cref="TransferReport.ProxyDigestStaysAvailable" />).</summary>
    internal bool ProxyDigestStaysAvailable { get; init; }

    /// <summary>Gets the server credentials the last perform was set up with, to which alone <see cref="DigestAuthorization" /> belongs.</summary>
    internal (string? UserPassword, string? UserName, string? Password) Credentials { get; init; }

    /// <summary>Gets the proxy and its credentials the last perform was set up with, to which alone <see cref="ProxyDigestAuthorization" /> belongs.</summary>
    internal (string? Proxy, int Port, string? UserPassword, string? UserName, string? Password) ProxyCredentials { get; init; }

    /// <summary>Gives the state without what only the last perform's origin may be sent.</summary>
    /// <returns>The picked scheme and the proxy's state alone.</returns>
    internal KeptHttpAuthentication ForAnotherOrigin() =>
        this with { DigestChallenges = [], DigestStaysAvailable = false, DigestAuthorization = null, HoldsDigestNonce = false };

    /// <summary>Gives the state marked as that of a perform set up with <paramref name="options" />.</summary>
    /// <param name="options">The perform's options.</param>
    /// <returns>The state with its credentials.</returns>
    internal KeptHttpAuthentication SetUpWith(EasyOptions options) =>
        this with { Credentials = CredentialsOf(options), ProxyCredentials = ProxyCredentialsOf(options) };

    /// <summary>
    /// Gives the state without the Digest answers, nonces and proxy challenges of other credentials or another proxy than <paramref name="options" /> names, which
    /// libcurl forgets when they are changed (upstream test1588, test1589 and test1686).
    /// </summary>
    /// <param name="options">The next perform's options.</param>
    /// <returns>The state for that perform.</returns>
    internal KeptHttpAuthentication ForCredentialsOf(EasyOptions options)
    {
        KeptHttpAuthentication kept = Credentials.Equals(CredentialsOf(options)) ? this : this with { DigestAuthorization = null, HoldsDigestNonce = false };
        return ProxyCredentials.Equals(ProxyCredentialsOf(options)) ? kept : kept with { ProxyDigestAuthorization = null, HoldsProxyDigestNonce = false, ProxyChallenges = null, ProxyDigestStaysAvailable = false };
    }

    private static (string? UserPassword, string? UserName, string? Password) CredentialsOf(EasyOptions options) =>
        (options.Authentication.UserPassword, options.Authentication.UserName, options.Authentication.Password);

    private static (string? Proxy, int Port, string? UserPassword, string? UserName, string? Password) ProxyCredentialsOf(EasyOptions options) =>
        (options.Proxy.Proxy, options.Proxy.ProxyPort, options.Authentication.ProxyUserPassword, options.Authentication.ProxyUserName, options.Authentication.ProxyPassword);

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
        ProxyAuthSchemePicked = ProxySchemePicked,
        KeptProxyChallenges = ProxyChallenges,
        HoldsDigestNonce = HoldsDigestNonce,
        HoldsProxyDigestNonce = HoldsProxyDigestNonce,
        ProxyDigestStaysAvailable = ProxyDigestStaysAvailable,
    };
}
