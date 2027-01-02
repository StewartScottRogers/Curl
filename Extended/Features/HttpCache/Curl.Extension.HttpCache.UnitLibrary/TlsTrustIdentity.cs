using Curl.Extension.Abstractions;

namespace Curl.Extension.HttpCache;

/// <summary>
/// How far the transfer trusted the server and the HTTPS proxy it fetched through (EXT-178, ADR-1567, ADR-2060): <c>-k</c>,
/// <c>--cacert</c>, <c>--capath</c>, <c>--ssl-no-revoke</c>, <c>--ssl-revoke-best-effort</c>, <c>--cert-status</c>, <c>--crlfile</c>,
/// <c>--pinnedpubkey</c> and the proxy's <c>--proxy-insecure</c>, <c>--proxy-cacert</c>, <c>--proxy-capath</c>,
/// <c>--proxy-crlfile</c> and <c>--proxy-pinnedpubkey</c>. A response fetched under one set of trust
/// settings is not served to a request under another, so a response fetched with certificate checking off never answers a
/// request that verifies. Files are named, not read: the settings, not the anchors' contents, choose the entry.
/// </summary>
internal static class TlsTrustIdentity
{
    /// <summary>
    /// The trust settings that differ from the default (the system store, verified, with the revocation check and no pin),
    /// one labelled line each, as key material for <see cref="CacheKey"/>; <see langword="null" /> when none does, so a
    /// default request keys as it did before.
    /// </summary>
    /// <param name="trust">The transfer's TLS trust settings.</param>
    public static string? MaterialOf(ExtensionTlsTrust trust)
    {
        string?[] lines =
        [
            Flag("insecure", trust.Insecure),
            Labelled("cacert", trust.CaCertificateFile),
            Labelled("capath", trust.CaCertificateDirectory),
            Flag("ssl-no-revoke", trust.SkipRevocationCheck),
            Labelled("pinnedpubkey", trust.PinnedPublicKey),
            Flag("proxy-insecure", trust.ProxyInsecure),
            Labelled("proxy-cacert", trust.ProxyCaCertificateFile),
            Labelled("proxy-capath", trust.ProxyCaCertificateDirectory),
            Labelled("proxy-pinnedpubkey", trust.ProxyPinnedPublicKey),
            Flag("ssl-revoke-best-effort", trust.RevocationCheckBestEffort),
            Flag("cert-status", trust.RequiresCertificateStatus),
            Labelled("crlfile", trust.CertificateRevocationListFile),
            Labelled("proxy-crlfile", trust.ProxyCertificateRevocationListFile),
        ];
        var present = lines.OfType<string>().ToArray();
        return present.Length == 0 ? null : string.Join('\n', present);
    }

    private static string? Flag(string label, bool isSet) => isSet ? "tls." + label : null;

    private static string? Labelled(string label, string? value) => value is null ? null : "tls." + label + "=" + value;
}
