namespace Curl.Extension.Abstractions;

/// <summary>
/// The TLS client certificates a transfer authenticates with, for an extension whose behaviour depends on who the
/// transfer is (the <c>--cache-dir</c> cache keys an entry on them, ADR-1541): the origin's <c>-E</c>/<c>--cert</c>,
/// <c>--cert-type</c> and <c>--key</c>, and the HTTPS proxy's <c>--proxy-cert</c>, <c>--proxy-cert-type</c> and <c>--proxy-key</c>.
/// Only file names and types: no pass phrase is carried.
/// </summary>
/// <param name="Certificate">The origin certificate file or name, without a trailing pass phrase, or <see langword="null" />.</param>
/// <param name="CertificateType">The <c>--cert-type</c> value, or <see langword="null" />.</param>
/// <param name="Key">The <c>--key</c> private key file, or <see langword="null" />.</param>
/// <param name="ProxyCertificate">The proxy certificate file or name, without a trailing pass phrase, or <see langword="null" />.</param>
/// <param name="ProxyCertificateType">The <c>--proxy-cert-type</c> value, or <see langword="null" />.</param>
/// <param name="ProxyKey">The <c>--proxy-key</c> private key file, or <see langword="null" />.</param>
public sealed record ExtensionClientCertificates(
    string? Certificate = null,
    string? CertificateType = null,
    string? Key = null,
    string? ProxyCertificate = null,
    string? ProxyCertificateType = null,
    string? ProxyKey = null);
