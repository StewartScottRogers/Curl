using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Picks one SASL mechanism from a mail server's list the way curl 8.24.0 does: the first,
/// in curl's preference order, that the server offers, the login options allow and the
/// request can use (ADR-0121, ADR-0123, ADR-0184).
/// </summary>
internal static class SaslMechanismRanking
{
    /// <summary>The SASL name of the EXTERNAL mechanism (RFC 4422 appendix A).</summary>
    internal const string External = "EXTERNAL";

    /// <summary>The SASL name of the GSSAPI mechanism (RFC 4752).</summary>
    internal const string Gssapi = "GSSAPI";

    /// <summary>The SASL name of the DIGEST-MD5 mechanism (RFC 2831).</summary>
    internal const string DigestMd5 = "DIGEST-MD5";

    /// <summary>The SASL name of the CRAM-MD5 mechanism (RFC 2195).</summary>
    internal const string CramMd5 = "CRAM-MD5";

    /// <summary>The SASL name of the OAUTHBEARER mechanism (RFC 7628).</summary>
    internal const string OAuthBearer = "OAUTHBEARER";

    /// <summary>The SASL name of Google's XOAUTH2 mechanism.</summary>
    internal const string XOAuth2 = "XOAUTH2";

    /// <summary>The SASL name of the PLAIN mechanism (RFC 4616).</summary>
    internal const string Plain = "PLAIN";

    /// <summary>The SASL name of the LOGIN mechanism (draft-murchison-sasl-login).</summary>
    internal const string Login = "LOGIN";

    /// <summary>The login option value that allows any mechanism.</summary>
    private const string AnyMechanism = "*";

    // Each mechanism in curl's preference order, with whether the request can use it and
    // whether it runs on a security context: EXTERNAL only when AUTH=EXTERNAL names it and the
    // password is empty or there is no credential; GSSAPI only with a user name naming a domain or realm, or an empty one
    // (curl's Curl_auth_user_contains_domain); the bearer mechanisms only with a token; the
    // others only with a user, and with a token only when AUTH= named them or any (*)
    // (measured, ADR-0123, ADR-0139, ADR-1361).
    private static readonly (string Name, Func<SaslRequest, bool> CanUse, bool RunsOnSecurityContext)[] CurlPreferenceOrder =
    [
        (External, CanUseExternal, false),
        (Gssapi, CanUseGssapi, true),
        (DigestMd5, CanUsePassword, false),
        (CramMd5, CanUsePassword, false),
        (OAuthBearer, HasBearerToken, false),
        (XOAuth2, HasBearerToken, false),
        (Plain, CanUsePassword, false),
        (Login, CanUsePassword, false),
    ];

    /// <summary>
    /// Gets the mechanism curl picks from <paramref name="offeredMechanisms" />.
    /// </summary>
    /// <param name="request">What the transfer may authenticate with.</param>
    /// <param name="offeredMechanisms">The server's mechanisms, compared case-insensitively.</param>
    /// <param name="securityContextsAvailable">
    /// Whether GSSAPI can be answered, which needs an <see cref="ISecurityContextFactory" />;
    /// without one it is treated as not offered.
    /// </param>
    /// <param name="sspiBuild">
    /// Whether to choose as curl's Windows (SSPI) build does, which picks GSSAPI whatever the password; otherwise as its
    /// GSS-API build does, which picks GSSAPI for a non-empty password only when <see cref="SaslRequest.RequiredMechanism" />
    /// names GSSAPI (<c>sasl_choose_krb5</c> in curl 8.24.0, upstream tests 5033 to 5037).
    /// </param>
    /// <returns>The chosen mechanism's SASL name, or <see langword="null" /> when none is usable.</returns>
    internal static string? PickFirst(SaslRequest request, IReadOnlyList<string> offeredMechanisms, bool securityContextsAvailable, bool sspiBuild) =>
        Array.Find(
            CurlPreferenceOrder,
            mechanism => (securityContextsAvailable || !mechanism.RunsOnSecurityContext)
                && IsOfferedAndUsable(mechanism.Name, mechanism.CanUse, request, offeredMechanisms)
                && (sspiBuild || !IsGssapiWithUnpreferredPassword(mechanism.Name, request))).Name;

    private static bool IsOfferedAndUsable(string name, Func<SaslRequest, bool> canUse, SaslRequest request, IReadOnlyList<string> offeredMechanisms) =>
        IsAllowed(name, request.RequiredMechanism)
            && offeredMechanisms.Contains(name, StringComparer.OrdinalIgnoreCase)
            && canUse(request);

    // curl's GSS-API build (no USE_WINDOWS_SSPI) skips GSSAPI for a user with a password unless GSSAPI is the one
    // mechanism preferred, so that PLAIN and the others are not passed over for Kerberos by default (upstream tests
    // 5033 to 5037); an empty password does not count as one.
    private static bool IsGssapiWithUnpreferredPassword(string mechanism, SaslRequest request) =>
        mechanism == Gssapi
        && request.Credential is { Password.Length: > 0 }
        && !string.Equals(request.RequiredMechanism, Gssapi, StringComparison.OrdinalIgnoreCase);

    private static bool IsAllowed(string mechanism, string? requiredMechanism) =>
        requiredMechanism is null or AnyMechanism || string.Equals(mechanism, requiredMechanism, StringComparison.OrdinalIgnoreCase);

    // curl's Curl_sasl_start checks only that the password is empty; with no credential at
    // all Curl_sasl_can_authenticate still lets EXTERNAL start, its message the empty user
    // name (upstream tests 838, 884 and 943, BL-1989).
    private static bool CanUseExternal(SaslRequest request) =>
        string.Equals(request.RequiredMechanism, External, StringComparison.OrdinalIgnoreCase)
            && (request.Credential?.Password ?? string.Empty).Length == 0;

    // curl's Curl_auth_user_contains_domain: a '\', '/' or '@' that is neither the first nor
    // the last character; an empty user name passes too, the default credentials.
    private static bool CanUseGssapi(SaslRequest request)
    {
        if (!CanUsePassword(request))
        {
            return false;
        }

        string user = request.Credential!.UserName;
        int separator = user.IndexOfAny(['\\', '/', '@']);
        return user.Length == 0 || (separator > 0 && separator < user.Length - 1);
    }

    private static bool HasBearerToken(SaslRequest request) => request.BearerToken is not null;

    // curl prefers only the bearer mechanisms once --oauth2-bearer is given, until an AUTH=
    // login option replaces that preference.
    private static bool CanUsePassword(SaslRequest request) =>
        request.Credential is not null && (request.BearerToken is null || request.RequiredMechanism is not null);
}
