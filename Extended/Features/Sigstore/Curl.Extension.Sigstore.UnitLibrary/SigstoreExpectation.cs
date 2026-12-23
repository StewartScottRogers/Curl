namespace Curl.Extension.Sigstore;

/// <summary>What the user asked a download to be verified against.</summary>
/// <param name="BundlePath">The Sigstore bundle's path, or <see langword="null" /> when only a companion option was given.</param>
/// <param name="Identity">The identity the signing certificate must name, or <see langword="null" /> when not given.</param>
/// <param name="Issuer">The OIDC issuer the signing certificate must name, or <see langword="null" /> for any.</param>
/// <param name="RootPath">The PEM file of trusted Fulcio CA certificates, or <see langword="null" /> when not given.</param>
/// <param name="TrustedRootPath">The <c>trusted_root.json</c> file, or <see langword="null" /> when not given.</param>
internal sealed record SigstoreExpectation(string? BundlePath, string? Identity, string? Issuer, string? RootPath, string? TrustedRootPath = null)
{
    /// <summary>The refusal of a bundle given without what it needs.</summary>
    public const string BundleNeedsCompanions = "--sigstore-bundle needs --sigstore-identity, and --sigstore-root or --sigstore-trusted-root";

    /// <summary>Gets whether the identity and at least one source of trusted Fulcio certificates were given.</summary>
    public bool IsComplete => Identity is not null && (RootPath ?? TrustedRootPath) is not null;

    /// <summary>Gets the options given beside the bundle, as a comma-separated list; empty when there are none.</summary>
    public string CompanionsGiven =>
        string.Join(", ", new[] { (Identity, "--sigstore-identity"), (RootPath, "--sigstore-root"), (TrustedRootPath, "--sigstore-trusted-root"), (Issuer, "--sigstore-issuer") }
            .Where(option => option.Item1 is not null).Select(option => option.Item2));
}
