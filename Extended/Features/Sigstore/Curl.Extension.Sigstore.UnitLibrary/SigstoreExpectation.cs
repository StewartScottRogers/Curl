namespace Curl.Extension.Sigstore;

/// <summary>What the user asked a download to be verified against.</summary>
/// <param name="BundlePath">The Sigstore bundle's path, or <see langword="null" /> when only a companion option was given.</param>
/// <param name="Identity">The identity the signing certificate must name, or <see langword="null" /> when not given.</param>
/// <param name="Issuer">The OIDC issuer the signing certificate must name, or <see langword="null" /> for any.</param>
/// <param name="RootPath">The PEM file of trusted Fulcio CA certificates, or <see langword="null" /> when not given.</param>
/// <param name="TrustedRootPath">The <c>trusted_root.json</c> file, or <see langword="null" /> when not given.</param>
/// <param name="KeyPath">The PEM file of the managed public key that must have signed, or <see langword="null" /> when not given.</param>
internal sealed record SigstoreExpectation(string? BundlePath, string? Identity, string? Issuer, string? RootPath, string? TrustedRootPath = null, string? KeyPath = null)
{
    /// <summary>The refusal of a bundle given without what it needs.</summary>
    public const string BundleNeedsCompanions = "--sigstore-bundle needs --sigstore-identity, and --sigstore-root or --sigstore-trusted-root; or --sigstore-key";

    /// <summary>The refusal of a managed key given with what is for a Fulcio certificate.</summary>
    public const string KeyReplacesCertificate = "--sigstore-key cannot be used with --sigstore-identity, --sigstore-issuer or --sigstore-root, which are for a bundle with a certificate";

    /// <summary>
    /// Gets why the options do not go together, or <see langword="null" /> when they do: a bundle, with either a managed key
    /// or an identity and at least one source of trusted Fulcio certificates.
    /// </summary>
    public string? Refusal =>
        BundlePath is null
            ? $"{CompanionsGiven} needs --sigstore-bundle"
            : KeyPath is null ? RefusalWithoutKey : RefusalWithKey;

    private string? RefusalWithoutKey => Identity is not null && (RootPath ?? TrustedRootPath) is not null ? null : BundleNeedsCompanions;

    private string? RefusalWithKey => (Identity ?? Issuer ?? RootPath) is null ? null : KeyReplacesCertificate;

    /// <summary>Gets the options given beside the bundle, as a comma-separated list; empty when there are none.</summary>
    public string CompanionsGiven =>
        string.Join(", ", new[] { (Identity, "--sigstore-identity"), (RootPath, "--sigstore-root"), (TrustedRootPath, "--sigstore-trusted-root"), (Issuer, "--sigstore-issuer"), (KeyPath, "--sigstore-key") }
            .Where(option => option.Item1 is not null).Select(option => option.Item2));
}
