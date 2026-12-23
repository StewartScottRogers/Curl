using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Description;
using Curl.Extension.Abstractions.Transfer;

namespace Curl.Extension.Sigstore;

/// <summary>
/// The <c>--sigstore-bundle</c> extension (ADR-1101): writes a downloaded file only once a Sigstore bundle shows it was
/// signed by the expected identity, as <c>cosign verify-blob</c> checks it. <c>Curl.Extension.Composition</c>
/// registers its options, description and transfer hook.
/// </summary>
public static class SigstoreExtension
{
    /// <summary>Gets the <c>--sigstore-bundle &lt;file&gt;</c> option.</summary>
    public static ExtensionOption BundleOption { get; } = new(
        "sigstore-bundle",
        ExtensionOptionArgument.Value,
        "Write the download only if this Sigstore bundle verifies it");

    /// <summary>Gets the <c>--sigstore-identity &lt;identity&gt;</c> option.</summary>
    public static ExtensionOption IdentityOption { get; } = new(
        "sigstore-identity",
        ExtensionOptionArgument.Value,
        "The e-mail address or URI the signing certificate must name (needed with --sigstore-bundle)");

    /// <summary>Gets the <c>--sigstore-issuer &lt;url&gt;</c> option.</summary>
    public static ExtensionOption IssuerOption { get; } = new(
        "sigstore-issuer",
        ExtensionOptionArgument.Value,
        "The OIDC issuer the signing certificate must name (default: any)");

    /// <summary>Gets the <c>--sigstore-root &lt;pem-file&gt;</c> option.</summary>
    public static ExtensionOption RootOption { get; } = new(
        "sigstore-root",
        ExtensionOptionArgument.Value,
        "PEM file of the Fulcio CA certificates to trust (needed with --sigstore-bundle unless --sigstore-trusted-root is given)");

    /// <summary>Gets the <c>--sigstore-trusted-root &lt;json-file&gt;</c> option.</summary>
    public static ExtensionOption TrustedRootOption { get; } = new(
        "sigstore-trusted-root",
        ExtensionOptionArgument.Value,
        "Sigstore trusted_root.json of the Fulcio CAs, transparency logs, certificate transparency logs and timestamp authorities to trust (default: the public Rekor v1 and certificate transparency logs, with the CAs of --sigstore-root)");

    /// <summary>Gets what <c>curl --extended-help</c> says about the extension.</summary>
    public static ExtensionDescription Description { get; } = new(
        "sigstore",
        "Verifies a download against a Sigstore bundle - digest, signature, signing time, Fulcio certificate chain, transparency log inclusion and signer identity - before writing it. The signature is over the download, or over a DSSE envelope whose in-toto statement names the download's digest; what the statement claims (its predicate) is not judged. The signing time must be proven by a trusted log's signed entry timestamp or a trusted authority's RFC 3161 timestamp, and every RFC 3161 timestamp must verify when the trusted root lists a timestamp authority. The signing certificate must carry a signed certificate timestamp by a trusted certificate transparency log; one without is accepted only when the trusted root lists no such log. Every transparency log entry must be for the signature and prove its inclusion: a Merkle inclusion proof that leads to the root hash of a checkpoint signed by a trusted log. A v0.1 bundle may give the signed entry timestamp instead. A bundle without a log entry is accepted only when the trusted root lists no log.",
        [],
        [BundleOption, IdentityOption, IssuerOption, RootOption, TrustedRootOption],
        new Uri("https://docs.sigstore.dev/about/bundle/"));

    /// <summary>
    /// Gives the extension's transfer hook when the option group gave any <c>--sigstore-*</c> option; a companion option
    /// without <c>--sigstore-bundle</c> makes the hook refuse the transfer with exit code 2 rather than download unverified.
    /// </summary>
    /// <param name="values">The option group's extension options.</param>
    /// <returns>The hook, or <see langword="null" /> when no <c>--sigstore-*</c> option was given.</returns>
    public static ITransferHook? HookFor(ExtensionOptionValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        SigstoreExpectation expectation = new(values.ValueOf(BundleOption), values.ValueOf(IdentityOption), values.ValueOf(IssuerOption), values.ValueOf(RootOption), values.ValueOf(TrustedRootOption));
        if (expectation.BundlePath is null)
        {
            return expectation.CompanionsGiven.Length == 0 ? null : throw new ArgumentException($"{expectation.CompanionsGiven} needs --sigstore-bundle");
        }

        return expectation.IsComplete ? new SigstoreTransferHook(expectation) : throw new ArgumentException(SigstoreExpectation.BundleNeedsCompanions);
    }
}
