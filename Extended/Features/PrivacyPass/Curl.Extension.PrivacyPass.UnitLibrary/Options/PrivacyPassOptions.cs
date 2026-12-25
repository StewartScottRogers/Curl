using System.Security.Cryptography;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Description;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.PrivacyPass.Options;

/// <summary>
/// The Privacy Pass extension's option, its description and its transfer hook activator (ADR-1110):
/// <c>--privacy-pass &lt;issuer request URL or origin&gt;</c> answers a <c>PrivateToken</c> challenge with a token from that issuer; an origin is discovered through its issuer directory (RFC 9578 §4).
/// </summary>
public static class PrivacyPassOptions
{
    /// <summary>Gets <c>--privacy-pass &lt;issuer request URL or origin&gt;</c>.</summary>
    public static ExtensionOption Issuer { get; } = new(
        "privacy-pass",
        ExtensionOptionArgument.Value,
        "Answer a 401 PrivateToken challenge with a Privacy Pass token (token type 1 or 2) from the issuer at this request URL, or at the request URL this issuer origin's directory gives");

    /// <summary>Gets the extension's description.</summary>
    public static ExtensionDescription Description { get; } = new(
        "privacy-pass",
        "Answers an HTTP 401 PrivateToken challenge with a Privacy Pass token, privately verifiable (VOPRF, token type 1) or publicly verifiable (Blind RSA, token type 2), issued by the --privacy-pass issuer (its request URL, or its origin to discover from its issuer directory), and sends the request again with it.",
        [],
        [Issuer],
        new Uri("https://www.rfc-editor.org/rfc/rfc9578"));

    /// <summary>Gives the hook when <c>--privacy-pass</c> was given, otherwise <see langword="null"/>.</summary>
    /// <param name="values">The option group's extension option values.</param>
    /// <returns>The hook, or <see langword="null"/>.</returns>
    public static ITransferHook? ActivatedBy(ExtensionOptionValues values) => ActivatedBy(values, RandomNumberGenerator.GetBytes);

    /// <summary>Gives the hook when <c>--privacy-pass</c> was given, otherwise <see langword="null"/>.</summary>
    /// <param name="values">The option group's extension option values.</param>
    /// <param name="randomBytes">Gives cryptographically random octets.</param>
    /// <returns>The hook, or <see langword="null"/>; a hook whose value is not an absolute URL fails its transfer with exit 2.</returns>
    internal static ITransferHook? ActivatedBy(ExtensionOptionValues values, Func<int, byte[]> randomBytes)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.ValueOf(Issuer) is { } value
            ? new PrivacyPassTransferHook(Uri.TryCreate(value, UriKind.Absolute, out var url) ? url : null, randomBytes)
            : null;
    }
}
