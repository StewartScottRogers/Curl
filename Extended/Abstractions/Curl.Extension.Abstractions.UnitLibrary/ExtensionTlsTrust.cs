namespace Curl.Extension.Abstractions;

/// <summary>
/// The transfer's own TLS trust settings, for an extension that opens a TLS connection of its own (for example
/// <c>--dns-over-tls</c>) and verifies the server's certificate as <c>--doh-url</c> does: against
/// <c>--cacert</c>/<c>--capath</c> in place of the system store, or not at all under <c>-k</c>, and without the revocation check under <c>--ssl-no-revoke</c>;
/// and for an extension whose stored results depend on how far the transfer trusted its peers (the <c>--cache-dir</c> cache
/// keys an entry on every setting here, EXT-178, ADR-1567), the public key pins and the HTTPS proxy's own trust settings.
/// </summary>
/// <param name="Insecure"><see langword="true" /> under <c>-k</c>/<c>--insecure</c>: the certificate is not verified.</param>
/// <param name="CaCertificateFile">The <c>--cacert</c> file, or <see langword="null" />.</param>
/// <param name="CaCertificateDirectory">The <c>--capath</c> directory, or <see langword="null" />.</param>
/// <param name="SkipRevocationCheck"><see langword="true" /> under <c>--ssl-no-revoke</c>: the Schannel build skips the revocation check.</param>
/// <param name="PinnedPublicKey">The <c>--pinnedpubkey</c> value, or <see langword="null" />.</param>
/// <param name="ProxyInsecure"><see langword="true" /> under <c>--proxy-insecure</c>: the HTTPS proxy's certificate is not verified.</param>
/// <param name="ProxyCaCertificateFile">The <c>--proxy-cacert</c> file, or <see langword="null" />.</param>
/// <param name="ProxyCaCertificateDirectory">The <c>--proxy-capath</c> directory, or <see langword="null" />.</param>
/// <param name="ProxyPinnedPublicKey">The <c>--proxy-pinnedpubkey</c> value, or <see langword="null" />.</param>
public sealed record ExtensionTlsTrust(
    bool Insecure = false,
    string? CaCertificateFile = null,
    string? CaCertificateDirectory = null,
    bool SkipRevocationCheck = false,
    string? PinnedPublicKey = null,
    bool ProxyInsecure = false,
    string? ProxyCaCertificateFile = null,
    string? ProxyCaCertificateDirectory = null,
    string? ProxyPinnedPublicKey = null);
