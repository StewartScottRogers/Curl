using System.Collections.Frozen;
using System.Net.Security;

namespace Curl.Networking;

/// <summary>
/// Turns <c>--ciphers</c> and <c>--tls13-ciphers</c> into the one list of suites
/// <see cref="CipherSuitesPolicy" /> takes, as ADR-0011 decides for the OpenSSL build of
/// curl: <c>--ciphers</c> is an OpenSSL cipher string, which <see cref="OpenSslCipherString" />
/// expands (ADR-0817); <c>--tls13-ciphers</c> entries are split on <c>:</c>, <c>,</c> and spaces, matched case-sensitively
/// against the IANA name and then the OpenSSL name, and unknown entries are dropped; a list
/// with no known entry is exit 59.
/// </summary>
internal static class OpenSslCipherSuites
{
    // OpenSSL's names for the TLS 1.2-and-below suites, in the order OpenSSL 3.5.10's aliases select them, as curl 8.24.0's
    // ClientHello shows it (ADR-0817, BL-7455); the PSK and SRP ones, which are never offered, follow.
    private static readonly (string OpenSslName, TlsCipherSuite Suite)[] Tls12Names =
    [
        ("ECDHE-ECDSA-AES256-GCM-SHA384", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384),
        ("ECDHE-RSA-AES256-GCM-SHA384", TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384),
        ("DHE-DSS-AES256-GCM-SHA384", TlsCipherSuite.TLS_DHE_DSS_WITH_AES_256_GCM_SHA384),
        ("DHE-RSA-AES256-GCM-SHA384", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_256_GCM_SHA384),
        ("ECDHE-ECDSA-CHACHA20-POLY1305", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_CHACHA20_POLY1305_SHA256),
        ("ECDHE-RSA-CHACHA20-POLY1305", TlsCipherSuite.TLS_ECDHE_RSA_WITH_CHACHA20_POLY1305_SHA256),
        ("DHE-RSA-CHACHA20-POLY1305", TlsCipherSuite.TLS_DHE_RSA_WITH_CHACHA20_POLY1305_SHA256),
        ("ECDHE-ECDSA-AES256-CCM", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_CCM),
        ("DHE-RSA-AES256-CCM", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_256_CCM),
        ("ECDHE-ECDSA-ARIA256-GCM-SHA384", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_ARIA_256_GCM_SHA384),
        ("ECDHE-ARIA256-GCM-SHA384", TlsCipherSuite.TLS_ECDHE_RSA_WITH_ARIA_256_GCM_SHA384),
        ("DHE-DSS-ARIA256-GCM-SHA384", TlsCipherSuite.TLS_DHE_DSS_WITH_ARIA_256_GCM_SHA384),
        ("DHE-RSA-ARIA256-GCM-SHA384", TlsCipherSuite.TLS_DHE_RSA_WITH_ARIA_256_GCM_SHA384),
        ("ADH-AES256-GCM-SHA384", TlsCipherSuite.TLS_DH_anon_WITH_AES_256_GCM_SHA384),
        ("ECDHE-ECDSA-AES128-GCM-SHA256", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256),
        ("ECDHE-RSA-AES128-GCM-SHA256", TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256),
        ("DHE-DSS-AES128-GCM-SHA256", TlsCipherSuite.TLS_DHE_DSS_WITH_AES_128_GCM_SHA256),
        ("DHE-RSA-AES128-GCM-SHA256", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_128_GCM_SHA256),
        ("ECDHE-ECDSA-AES128-CCM", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_CCM),
        ("DHE-RSA-AES128-CCM", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_128_CCM),
        ("ECDHE-ECDSA-ARIA128-GCM-SHA256", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_ARIA_128_GCM_SHA256),
        ("ECDHE-ARIA128-GCM-SHA256", TlsCipherSuite.TLS_ECDHE_RSA_WITH_ARIA_128_GCM_SHA256),
        ("DHE-DSS-ARIA128-GCM-SHA256", TlsCipherSuite.TLS_DHE_DSS_WITH_ARIA_128_GCM_SHA256),
        ("DHE-RSA-ARIA128-GCM-SHA256", TlsCipherSuite.TLS_DHE_RSA_WITH_ARIA_128_GCM_SHA256),
        ("ADH-AES128-GCM-SHA256", TlsCipherSuite.TLS_DH_anon_WITH_AES_128_GCM_SHA256),
        ("ECDHE-ECDSA-AES256-CCM8", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_CCM_8),
        ("ECDHE-ECDSA-AES128-CCM8", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_CCM_8),
        ("DHE-RSA-AES256-CCM8", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_256_CCM_8),
        ("DHE-RSA-AES128-CCM8", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_128_CCM_8),
        ("ECDHE-ECDSA-AES256-SHA384", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_CBC_SHA384),
        ("ECDHE-RSA-AES256-SHA384", TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA384),
        ("DHE-RSA-AES256-SHA256", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_256_CBC_SHA256),
        ("DHE-DSS-AES256-SHA256", TlsCipherSuite.TLS_DHE_DSS_WITH_AES_256_CBC_SHA256),
        ("ECDHE-ECDSA-CAMELLIA256-SHA384", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_CAMELLIA_256_CBC_SHA384),
        ("ECDHE-RSA-CAMELLIA256-SHA384", TlsCipherSuite.TLS_ECDHE_RSA_WITH_CAMELLIA_256_CBC_SHA384),
        ("DHE-RSA-CAMELLIA256-SHA256", TlsCipherSuite.TLS_DHE_RSA_WITH_CAMELLIA_256_CBC_SHA256),
        ("DHE-DSS-CAMELLIA256-SHA256", TlsCipherSuite.TLS_DHE_DSS_WITH_CAMELLIA_256_CBC_SHA256),
        ("ADH-AES256-SHA256", TlsCipherSuite.TLS_DH_anon_WITH_AES_256_CBC_SHA256),
        ("ADH-CAMELLIA256-SHA256", TlsCipherSuite.TLS_DH_anon_WITH_CAMELLIA_256_CBC_SHA256),
        ("ECDHE-ECDSA-AES128-SHA256", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_CBC_SHA256),
        ("ECDHE-RSA-AES128-SHA256", TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_CBC_SHA256),
        ("DHE-RSA-AES128-SHA256", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_128_CBC_SHA256),
        ("DHE-DSS-AES128-SHA256", TlsCipherSuite.TLS_DHE_DSS_WITH_AES_128_CBC_SHA256),
        ("ECDHE-ECDSA-CAMELLIA128-SHA256", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_CAMELLIA_128_CBC_SHA256),
        ("ECDHE-RSA-CAMELLIA128-SHA256", TlsCipherSuite.TLS_ECDHE_RSA_WITH_CAMELLIA_128_CBC_SHA256),
        ("DHE-RSA-CAMELLIA128-SHA256", TlsCipherSuite.TLS_DHE_RSA_WITH_CAMELLIA_128_CBC_SHA256),
        ("DHE-DSS-CAMELLIA128-SHA256", TlsCipherSuite.TLS_DHE_DSS_WITH_CAMELLIA_128_CBC_SHA256),
        ("ADH-AES128-SHA256", TlsCipherSuite.TLS_DH_anon_WITH_AES_128_CBC_SHA256),
        ("ADH-CAMELLIA128-SHA256", TlsCipherSuite.TLS_DH_anon_WITH_CAMELLIA_128_CBC_SHA256),
        ("ECDHE-ECDSA-AES256-SHA", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_CBC_SHA),
        ("ECDHE-RSA-AES256-SHA", TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA),
        ("DHE-RSA-AES256-SHA", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_256_CBC_SHA),
        ("DHE-DSS-AES256-SHA", TlsCipherSuite.TLS_DHE_DSS_WITH_AES_256_CBC_SHA),
        ("DHE-RSA-CAMELLIA256-SHA", TlsCipherSuite.TLS_DHE_RSA_WITH_CAMELLIA_256_CBC_SHA),
        ("DHE-DSS-CAMELLIA256-SHA", TlsCipherSuite.TLS_DHE_DSS_WITH_CAMELLIA_256_CBC_SHA),
        ("AECDH-AES256-SHA", TlsCipherSuite.TLS_ECDH_anon_WITH_AES_256_CBC_SHA),
        ("ADH-AES256-SHA", TlsCipherSuite.TLS_DH_anon_WITH_AES_256_CBC_SHA),
        ("ADH-CAMELLIA256-SHA", TlsCipherSuite.TLS_DH_anon_WITH_CAMELLIA_256_CBC_SHA),
        ("ECDHE-ECDSA-AES128-SHA", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_CBC_SHA),
        ("ECDHE-RSA-AES128-SHA", TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_CBC_SHA),
        ("DHE-RSA-AES128-SHA", TlsCipherSuite.TLS_DHE_RSA_WITH_AES_128_CBC_SHA),
        ("DHE-DSS-AES128-SHA", TlsCipherSuite.TLS_DHE_DSS_WITH_AES_128_CBC_SHA),
        ("DHE-RSA-CAMELLIA128-SHA", TlsCipherSuite.TLS_DHE_RSA_WITH_CAMELLIA_128_CBC_SHA),
        ("DHE-DSS-CAMELLIA128-SHA", TlsCipherSuite.TLS_DHE_DSS_WITH_CAMELLIA_128_CBC_SHA),
        ("AECDH-AES128-SHA", TlsCipherSuite.TLS_ECDH_anon_WITH_AES_128_CBC_SHA),
        ("ADH-AES128-SHA", TlsCipherSuite.TLS_DH_anon_WITH_AES_128_CBC_SHA),
        ("ADH-CAMELLIA128-SHA", TlsCipherSuite.TLS_DH_anon_WITH_CAMELLIA_128_CBC_SHA),
        ("ECDHE-ECDSA-NULL-SHA", TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_NULL_SHA),
        ("ECDHE-RSA-NULL-SHA", TlsCipherSuite.TLS_ECDHE_RSA_WITH_NULL_SHA),
        ("AECDH-NULL-SHA", TlsCipherSuite.TLS_ECDH_anon_WITH_NULL_SHA),
        ("AES256-GCM-SHA384", TlsCipherSuite.TLS_RSA_WITH_AES_256_GCM_SHA384),
        ("AES256-CCM", TlsCipherSuite.TLS_RSA_WITH_AES_256_CCM),
        ("ARIA256-GCM-SHA384", TlsCipherSuite.TLS_RSA_WITH_ARIA_256_GCM_SHA384),
        ("AES128-GCM-SHA256", TlsCipherSuite.TLS_RSA_WITH_AES_128_GCM_SHA256),
        ("AES128-CCM", TlsCipherSuite.TLS_RSA_WITH_AES_128_CCM),
        ("ARIA128-GCM-SHA256", TlsCipherSuite.TLS_RSA_WITH_ARIA_128_GCM_SHA256),
        ("AES256-CCM8", TlsCipherSuite.TLS_RSA_WITH_AES_256_CCM_8),
        ("AES128-CCM8", TlsCipherSuite.TLS_RSA_WITH_AES_128_CCM_8),
        ("AES256-SHA256", TlsCipherSuite.TLS_RSA_WITH_AES_256_CBC_SHA256),
        ("CAMELLIA256-SHA256", TlsCipherSuite.TLS_RSA_WITH_CAMELLIA_256_CBC_SHA256),
        ("AES128-SHA256", TlsCipherSuite.TLS_RSA_WITH_AES_128_CBC_SHA256),
        ("CAMELLIA128-SHA256", TlsCipherSuite.TLS_RSA_WITH_CAMELLIA_128_CBC_SHA256),
        ("NULL-SHA256", TlsCipherSuite.TLS_RSA_WITH_NULL_SHA256),
        ("AES256-SHA", TlsCipherSuite.TLS_RSA_WITH_AES_256_CBC_SHA),
        ("CAMELLIA256-SHA", TlsCipherSuite.TLS_RSA_WITH_CAMELLIA_256_CBC_SHA),
        ("AES128-SHA", TlsCipherSuite.TLS_RSA_WITH_AES_128_CBC_SHA),
        ("CAMELLIA128-SHA", TlsCipherSuite.TLS_RSA_WITH_CAMELLIA_128_CBC_SHA),
        ("NULL-SHA", TlsCipherSuite.TLS_RSA_WITH_NULL_SHA),
        ("NULL-MD5", TlsCipherSuite.TLS_RSA_WITH_NULL_MD5),
        ("RSA-PSK-AES256-GCM-SHA384", TlsCipherSuite.TLS_RSA_PSK_WITH_AES_256_GCM_SHA384),
        ("DHE-PSK-AES256-GCM-SHA384", TlsCipherSuite.TLS_DHE_PSK_WITH_AES_256_GCM_SHA384),
        ("RSA-PSK-CHACHA20-POLY1305", TlsCipherSuite.TLS_RSA_PSK_WITH_CHACHA20_POLY1305_SHA256),
        ("DHE-PSK-CHACHA20-POLY1305", TlsCipherSuite.TLS_DHE_PSK_WITH_CHACHA20_POLY1305_SHA256),
        ("ECDHE-PSK-CHACHA20-POLY1305", TlsCipherSuite.TLS_ECDHE_PSK_WITH_CHACHA20_POLY1305_SHA256),
        ("DHE-PSK-AES256-CCM", TlsCipherSuite.TLS_DHE_PSK_WITH_AES_256_CCM),
        ("RSA-PSK-ARIA256-GCM-SHA384", TlsCipherSuite.TLS_RSA_PSK_WITH_ARIA_256_GCM_SHA384),
        ("DHE-PSK-ARIA256-GCM-SHA384", TlsCipherSuite.TLS_DHE_PSK_WITH_ARIA_256_GCM_SHA384),
        ("PSK-AES256-GCM-SHA384", TlsCipherSuite.TLS_PSK_WITH_AES_256_GCM_SHA384),
        ("PSK-CHACHA20-POLY1305", TlsCipherSuite.TLS_PSK_WITH_CHACHA20_POLY1305_SHA256),
        ("PSK-AES256-CCM", TlsCipherSuite.TLS_PSK_WITH_AES_256_CCM),
        ("PSK-ARIA256-GCM-SHA384", TlsCipherSuite.TLS_PSK_WITH_ARIA_256_GCM_SHA384),
        ("RSA-PSK-AES128-GCM-SHA256", TlsCipherSuite.TLS_RSA_PSK_WITH_AES_128_GCM_SHA256),
        ("DHE-PSK-AES128-GCM-SHA256", TlsCipherSuite.TLS_DHE_PSK_WITH_AES_128_GCM_SHA256),
        ("DHE-PSK-AES128-CCM", TlsCipherSuite.TLS_DHE_PSK_WITH_AES_128_CCM),
        ("RSA-PSK-ARIA128-GCM-SHA256", TlsCipherSuite.TLS_RSA_PSK_WITH_ARIA_128_GCM_SHA256),
        ("DHE-PSK-ARIA128-GCM-SHA256", TlsCipherSuite.TLS_DHE_PSK_WITH_ARIA_128_GCM_SHA256),
        ("PSK-AES128-GCM-SHA256", TlsCipherSuite.TLS_PSK_WITH_AES_128_GCM_SHA256),
        ("PSK-AES128-CCM", TlsCipherSuite.TLS_PSK_WITH_AES_128_CCM),
        ("PSK-ARIA128-GCM-SHA256", TlsCipherSuite.TLS_PSK_WITH_ARIA_128_GCM_SHA256),
        ("DHE-PSK-AES256-CCM8", TlsCipherSuite.TLS_PSK_DHE_WITH_AES_256_CCM_8),
        ("DHE-PSK-AES128-CCM8", TlsCipherSuite.TLS_PSK_DHE_WITH_AES_128_CCM_8),
        ("PSK-AES256-CCM8", TlsCipherSuite.TLS_PSK_WITH_AES_256_CCM_8),
        ("PSK-AES128-CCM8", TlsCipherSuite.TLS_PSK_WITH_AES_128_CCM_8),
        ("ECDHE-PSK-AES256-CBC-SHA384", TlsCipherSuite.TLS_ECDHE_PSK_WITH_AES_256_CBC_SHA384),
        ("ECDHE-PSK-AES256-CBC-SHA", TlsCipherSuite.TLS_ECDHE_PSK_WITH_AES_256_CBC_SHA),
        ("SRP-DSS-AES-256-CBC-SHA", TlsCipherSuite.TLS_SRP_SHA_DSS_WITH_AES_256_CBC_SHA),
        ("SRP-RSA-AES-256-CBC-SHA", TlsCipherSuite.TLS_SRP_SHA_RSA_WITH_AES_256_CBC_SHA),
        ("SRP-AES-256-CBC-SHA", TlsCipherSuite.TLS_SRP_SHA_WITH_AES_256_CBC_SHA),
        ("RSA-PSK-AES256-CBC-SHA384", TlsCipherSuite.TLS_RSA_PSK_WITH_AES_256_CBC_SHA384),
        ("DHE-PSK-AES256-CBC-SHA384", TlsCipherSuite.TLS_DHE_PSK_WITH_AES_256_CBC_SHA384),
        ("RSA-PSK-AES256-CBC-SHA", TlsCipherSuite.TLS_RSA_PSK_WITH_AES_256_CBC_SHA),
        ("DHE-PSK-AES256-CBC-SHA", TlsCipherSuite.TLS_DHE_PSK_WITH_AES_256_CBC_SHA),
        ("ECDHE-PSK-CAMELLIA256-SHA384", TlsCipherSuite.TLS_ECDHE_PSK_WITH_CAMELLIA_256_CBC_SHA384),
        ("RSA-PSK-CAMELLIA256-SHA384", TlsCipherSuite.TLS_RSA_PSK_WITH_CAMELLIA_256_CBC_SHA384),
        ("DHE-PSK-CAMELLIA256-SHA384", TlsCipherSuite.TLS_DHE_PSK_WITH_CAMELLIA_256_CBC_SHA384),
        ("PSK-AES256-CBC-SHA384", TlsCipherSuite.TLS_PSK_WITH_AES_256_CBC_SHA384),
        ("PSK-AES256-CBC-SHA", TlsCipherSuite.TLS_PSK_WITH_AES_256_CBC_SHA),
        ("PSK-CAMELLIA256-SHA384", TlsCipherSuite.TLS_PSK_WITH_CAMELLIA_256_CBC_SHA384),
        ("ECDHE-PSK-AES128-CBC-SHA256", TlsCipherSuite.TLS_ECDHE_PSK_WITH_AES_128_CBC_SHA256),
        ("ECDHE-PSK-AES128-CBC-SHA", TlsCipherSuite.TLS_ECDHE_PSK_WITH_AES_128_CBC_SHA),
        ("SRP-DSS-AES-128-CBC-SHA", TlsCipherSuite.TLS_SRP_SHA_DSS_WITH_AES_128_CBC_SHA),
        ("SRP-RSA-AES-128-CBC-SHA", TlsCipherSuite.TLS_SRP_SHA_RSA_WITH_AES_128_CBC_SHA),
        ("SRP-AES-128-CBC-SHA", TlsCipherSuite.TLS_SRP_SHA_WITH_AES_128_CBC_SHA),
        ("RSA-PSK-AES128-CBC-SHA256", TlsCipherSuite.TLS_RSA_PSK_WITH_AES_128_CBC_SHA256),
        ("DHE-PSK-AES128-CBC-SHA256", TlsCipherSuite.TLS_DHE_PSK_WITH_AES_128_CBC_SHA256),
        ("RSA-PSK-AES128-CBC-SHA", TlsCipherSuite.TLS_RSA_PSK_WITH_AES_128_CBC_SHA),
        ("DHE-PSK-AES128-CBC-SHA", TlsCipherSuite.TLS_DHE_PSK_WITH_AES_128_CBC_SHA),
        ("ECDHE-PSK-CAMELLIA128-SHA256", TlsCipherSuite.TLS_ECDHE_PSK_WITH_CAMELLIA_128_CBC_SHA256),
        ("RSA-PSK-CAMELLIA128-SHA256", TlsCipherSuite.TLS_RSA_PSK_WITH_CAMELLIA_128_CBC_SHA256),
        ("DHE-PSK-CAMELLIA128-SHA256", TlsCipherSuite.TLS_DHE_PSK_WITH_CAMELLIA_128_CBC_SHA256),
        ("PSK-AES128-CBC-SHA256", TlsCipherSuite.TLS_PSK_WITH_AES_128_CBC_SHA256),
        ("PSK-AES128-CBC-SHA", TlsCipherSuite.TLS_PSK_WITH_AES_128_CBC_SHA),
        ("PSK-CAMELLIA128-SHA256", TlsCipherSuite.TLS_PSK_WITH_CAMELLIA_128_CBC_SHA256),
        ("ECDHE-PSK-NULL-SHA384", TlsCipherSuite.TLS_ECDHE_PSK_WITH_NULL_SHA384),
        ("ECDHE-PSK-NULL-SHA256", TlsCipherSuite.TLS_ECDHE_PSK_WITH_NULL_SHA256),
        ("ECDHE-PSK-NULL-SHA", TlsCipherSuite.TLS_ECDHE_PSK_WITH_NULL_SHA),
        ("RSA-PSK-NULL-SHA384", TlsCipherSuite.TLS_RSA_PSK_WITH_NULL_SHA384),
        ("RSA-PSK-NULL-SHA256", TlsCipherSuite.TLS_RSA_PSK_WITH_NULL_SHA256),
        ("DHE-PSK-NULL-SHA384", TlsCipherSuite.TLS_DHE_PSK_WITH_NULL_SHA384),
        ("DHE-PSK-NULL-SHA256", TlsCipherSuite.TLS_DHE_PSK_WITH_NULL_SHA256),
        ("RSA-PSK-NULL-SHA", TlsCipherSuite.TLS_RSA_PSK_WITH_NULL_SHA),
        ("DHE-PSK-NULL-SHA", TlsCipherSuite.TLS_DHE_PSK_WITH_NULL_SHA),
        ("PSK-NULL-SHA384", TlsCipherSuite.TLS_PSK_WITH_NULL_SHA384),
        ("PSK-NULL-SHA256", TlsCipherSuite.TLS_PSK_WITH_NULL_SHA256),
        ("PSK-NULL-SHA", TlsCipherSuite.TLS_PSK_WITH_NULL_SHA),
    ];

    // A suite no alias selects (3DES is disabled in OpenSSL 3.5), kept for its name.
    private static readonly (string OpenSslName, TlsCipherSuite Suite)[] Tls12NamedOnlyNames =
    [
        ("DHE-DSS-DES-CBC3-SHA", TlsCipherSuite.TLS_DHE_DSS_WITH_3DES_EDE_CBC_SHA),
    ];

    // What OpenSSL's DEFAULT leaves out of the table, by a part of the name; PSK and SRP suites are never offered anyway.
    private static readonly string[] NotDefaultNameParts = ["-DSS-", "CCM", "ARIA", "CAMELLIA", "NULL", "ADH-", "AECDH-", "PSK", "SRP-"];

    private static readonly FrozenDictionary<string, TlsCipherSuite> Tls12SuitesByOpenSslName =
        Tls12Names.Concat(Tls12NamedOnlyNames).ToFrozenDictionary(entry => entry.OpenSslName, entry => entry.Suite, StringComparer.Ordinal);

    // Every TLS 1.3 suite; OpenSSL names them by their IANA names.
    private static readonly FrozenSet<TlsCipherSuite> Tls13Suites = new[]
    {
        TlsCipherSuite.TLS_AES_128_GCM_SHA256,
        TlsCipherSuite.TLS_AES_256_GCM_SHA384,
        TlsCipherSuite.TLS_CHACHA20_POLY1305_SHA256,
        TlsCipherSuite.TLS_AES_128_CCM_SHA256,
        TlsCipherSuite.TLS_AES_128_CCM_8_SHA256,
    }.ToFrozenSet();

    private static readonly char[] EntrySeparators = [':', ',', ' '];

    private const string IanaNamePrefix = "TLS_";

    /// <summary>
    /// Gets the TLS 1.3 suites offered when <c>--tls13-ciphers</c> is absent: OpenSSL's
    /// documented default, in its order.
    /// </summary>
    public static IReadOnlyList<TlsCipherSuite> DefaultTls13Suites { get; } =
    [
        TlsCipherSuite.TLS_AES_256_GCM_SHA384,
        TlsCipherSuite.TLS_CHACHA20_POLY1305_SHA256,
        TlsCipherSuite.TLS_AES_128_GCM_SHA256,
    ];

    /// <summary>
    /// Gets the TLS 1.2-and-below suites offered when <c>--ciphers</c> is absent or
    /// starts with <c>DEFAULT</c>: OpenSSL's DEFAULT list, the suites in the OpenSSL name
    /// table that curl 8.24.0 offers for it, in its order.
    /// </summary>
    public static IReadOnlyList<TlsCipherSuite> DefaultTls12Suites { get; } =
        Tls12Names.Where(entry => !NotDefaultNameParts.Any(part => entry.OpenSslName.Contains(part, StringComparison.Ordinal))).Select(entry => entry.Suite).ToArray();

    /// <summary>
    /// Gets the suites OpenSSL's cipher-string aliases select from, with their OpenSSL
    /// names, in the order of OpenSSL's ALL list.
    /// </summary>
    internal static IReadOnlyList<(string OpenSslName, TlsCipherSuite Suite)> AliasedTls12Names => Tls12Names;

    /// <summary>
    /// Gets every TLS 1.2-and-below suite the table names, the ones no alias selects included.
    /// </summary>
    internal static IEnumerable<(string OpenSslName, TlsCipherSuite Suite)> NamedTls12Suites => Tls12Names.Concat(Tls12NamedOnlyNames);

    /// <summary>
    /// Tells whether a suite is a TLS 1.3 one, which <c>--ciphers</c> never selects.
    /// </summary>
    /// <param name="suite">The suite.</param>
    /// <returns><see langword="true" /> for a TLS 1.3 suite.</returns>
    internal static bool IsTls13(TlsCipherSuite suite) => Tls13Suites.Contains(suite);

    /// <summary>
    /// Chooses the suites for a handshake from the two option values.
    /// </summary>
    /// <param name="ciphers">The <c>--ciphers</c> value, or <see langword="null" />.</param>
    /// <param name="tls13Ciphers">The <c>--tls13-ciphers</c> value, or <see langword="null" />.</param>
    /// <param name="systemPolicy">The system's <c>openssl.cnf</c> policy, whose lists stand where an option is not given and may be empty (ADR-1879).</param>
    /// <returns>
    /// <see langword="null" /> suites and message when neither an option nor the policy sets a list, so the caller
    /// decides what to offer (ADR-1802); the TLS 1.3 suites followed by the TLS 1.2-and-below suites when both options
    /// have a known entry; otherwise the exit 59 message for the first option that has none.
    /// </returns>
    public static (IReadOnlyList<TlsCipherSuite>? Suites, string? FailureMessage) Select(string? ciphers, string? tls13Ciphers, OpenSslSystemPolicy? systemPolicy = null)
    {
        systemPolicy ??= OpenSslSystemPolicy.None;
        return ciphers is null && tls13Ciphers is null && systemPolicy.KeepsDefaultSuites
            ? (null, null)
            : SelectNamed(ciphers, tls13Ciphers, systemPolicy);
    }

    private static (IReadOnlyList<TlsCipherSuite>? Suites, string? FailureMessage) SelectNamed(string? ciphers, string? tls13Ciphers, OpenSslSystemPolicy systemPolicy)
    {
        if (Tls12SuitesOf(ciphers, systemPolicy) is not { } tls12Suites)
        {
            return (null, TlsFailureMessages.OpenSslCipherListUnusable(ciphers!));
        }

        return Tls13SuitesOf(tls13Ciphers, systemPolicy) is { } tls13Suites
            ? (tls13Suites.Concat(tls12Suites).ToArray(), null)
            : (null, TlsFailureMessages.OpenSslTls13CipherSuiteUnusable(tls13Ciphers!));
    }

    // Null when --ciphers names no suite; the policy's list may be empty.
    private static IReadOnlyList<TlsCipherSuite>? Tls12SuitesOf(string? ciphers, OpenSslSystemPolicy systemPolicy) =>
        ciphers is null ? systemPolicy.Tls12Suites ?? DefaultTls12Suites : NamedUnderPolicy(ciphers, systemPolicy);

    // Suite B turned on by openssl.cnf stays on: only a value that names a mode itself changes the list (BL-7460).
    private static IReadOnlyList<TlsCipherSuite>? NamedUnderPolicy(string ciphers, OpenSslSystemPolicy systemPolicy) =>
        systemPolicy.SuiteB is { } suiteB && OpenSslSuiteB.NamedBy(ciphers) is null ? suiteB.Suites : NamedOrNull(OpenSslCipherString.Expand(ciphers));

    // The same for --tls13-ciphers.
    private static IReadOnlyList<TlsCipherSuite>? Tls13SuitesOf(string? tls13Ciphers, OpenSslSystemPolicy systemPolicy) =>
        tls13Ciphers is null ? systemPolicy.Tls13Suites ?? DefaultTls13Suites : NamedOrNull(ParseTls13List(tls13Ciphers));

    private static IReadOnlyList<TlsCipherSuite>? NamedOrNull(IReadOnlyList<TlsCipherSuite>? suites) => suites is { Count: > 0 } ? suites : null;

    /// <summary>
    /// The exit 59 message this build gives when it cannot apply the options at all, as on
    /// a platform without <see cref="CipherSuitesPolicy" />: the one for <c>--ciphers</c>
    /// when it is given, otherwise the one for <c>--tls13-ciphers</c>, and OpenSSL's <c>no ciphers available</c> when only
    /// the system's <c>openssl.cnf</c> sets a list.
    /// </summary>
    /// <param name="ciphers">The <c>--ciphers</c> value, or <see langword="null" />.</param>
    /// <param name="tls13Ciphers">The <c>--tls13-ciphers</c> value, or <see langword="null" />.</param>
    /// <returns>The message curl prints.</returns>
    public static string Unapplied(string? ciphers, string? tls13Ciphers) =>
        ciphers is not null ? TlsFailureMessages.OpenSslCipherListUnusable(ciphers)
            : tls13Ciphers is not null ? TlsFailureMessages.OpenSslTls13CipherSuiteUnusable(tls13Ciphers)
            : TlsFailureMessages.OpenSslNoCiphersAvailable;

    /// <summary>
    /// Finds the suite an entry names: its IANA name, the <see cref="TlsCipherSuite" />
    /// member name, or else its OpenSSL name.
    /// </summary>
    /// <param name="entry">One entry of a list.</param>
    /// <returns>The suite, or <see langword="null" /> for a name neither table holds.</returns>
    public static TlsCipherSuite? Find(string entry)
    {
        // Enum.TryParse also takes digits, which name no suite; every member begins TLS_.
        if (entry.StartsWith(IanaNamePrefix, StringComparison.Ordinal)
            && Enum.TryParse<TlsCipherSuite>(entry, ignoreCase: false, out var ianaSuite))
        {
            return ianaSuite;
        }

        return Tls12SuitesByOpenSslName.TryGetValue(entry, out var openSslSuite) ? openSslSuite : null;
    }

    /// <summary>Reads a list of TLS 1.3 suites, keeping the known ones in the order given, each once.</summary>
    /// <param name="value">The <c>--tls13-ciphers</c> or <c>Ciphersuites</c> value.</param>
    /// <returns>The suites, possibly none.</returns>
    internal static IReadOnlyList<TlsCipherSuite> ParseTls13List(string value)
    {
        var suites = new List<TlsCipherSuite>();
        foreach (var entry in value.Split(EntrySeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (Find(entry) is { } suite && Tls13Suites.Contains(suite) && !suites.Contains(suite))
            {
                suites.Add(suite);
            }
        }

        return suites;
    }
}
