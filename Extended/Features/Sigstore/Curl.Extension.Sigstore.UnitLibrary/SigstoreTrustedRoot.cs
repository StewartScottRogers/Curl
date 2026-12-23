using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace Curl.Extension.Sigstore;

/// <summary>
/// Who is trusted to issue signing certificates and to say when a signature was made (protobuf-specs
/// <c>sigstore_trustroot.proto</c>, <c>TrustedRoot</c>, whose proto3 JSON form is <c>trusted_root.json</c>).
/// </summary>
/// <param name="CertificateAuthorities">The Fulcio authorities.</param>
/// <param name="TransparencyLogs">The transparency logs.</param>
/// <param name="TimestampAuthorities">The RFC 3161 timestamp authorities.</param>
internal sealed record SigstoreTrustedRoot(
    IReadOnlyList<TrustedCertificateAuthority> CertificateAuthorities,
    IReadOnlyList<TransparencyLogKey> TransparencyLogs,
    IReadOnlyList<TrustedCertificateAuthority> TimestampAuthorities)
{
    private const string MediaTypePrefix = "application/vnd.dev.sigstore.trustedroot";

    private const string SchemeSeparator = "://";

    private static readonly byte[] PublicRekorKey = Convert.FromBase64String(
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE2G2Y+2tabdTV5BcGiBIx0a9fAFwrkBbmLSGtks4L3qX6yYY0zufBnhC8Ur/iy55GhWP/9A/bY2LhC30M9+RYtw==");

    /// <summary>Gets the trust used when no trusted root is given: only Sigstore's public Rekor v1 log, <c>rekor.sigstore.dev</c>.</summary>
    public static SigstoreTrustedRoot PublicRekorOnly { get; } = new([], [new(SHA256.HashData(PublicRekorKey), PublicRekorKey, ValidityPeriod.Always, "rekor.sigstore.dev")], []);

    /// <summary>Reads a trusted root.</summary>
    /// <param name="json">The <c>trusted_root.json</c> bytes.</param>
    /// <returns>The trusted root, or <see langword="null" /> when it is not one.</returns>
    public static SigstoreTrustedRoot? Parse(ReadOnlyMemory<byte> json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return root.GetProperty("mediaType").GetString()?.StartsWith(MediaTypePrefix, StringComparison.Ordinal) == true
                ? new SigstoreTrustedRoot(
                    AuthoritiesIn(root, "certificateAuthorities"),
                    [.. Proto3Json.ItemsOf(root, "tlogs").Select(LogOf)],
                    AuthoritiesIn(root, "timestampAuthorities"))
                : null;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or CryptographicException)
        {
            return null;
        }
    }

    private static IReadOnlyList<TrustedCertificateAuthority> AuthoritiesIn(JsonElement root, string name) =>
        [.. Proto3Json.ItemsOf(root, name).Select(AuthorityOf)];

    private static TrustedCertificateAuthority AuthorityOf(JsonElement authority) =>
        new(
            [.. authority.GetProperty("certChain").GetProperty("certificates").EnumerateArray().Select(certificate => X509CertificateLoader.LoadCertificate(certificate.GetProperty("rawBytes").GetBytesFromBase64()))],
            ValidityPeriodOf(authority));

    private static TransparencyLogKey LogOf(JsonElement log)
    {
        var publicKey = log.GetProperty("publicKey");
        return new(log.GetProperty("logId").GetProperty("keyId").GetBytesFromBase64(), publicKey.GetProperty("rawBytes").GetBytesFromBase64(), ValidityPeriodOf(publicKey), NameOf(log));
    }

    // protobuf-specs: the name in a log's checkpoints is its base URL without the scheme.
    private static string NameOf(JsonElement log)
    {
        var baseUrl = Proto3Json.MemberOf(log, "baseUrl")?.GetString() ?? string.Empty;
        var schemeEnd = baseUrl.IndexOf(SchemeSeparator, StringComparison.Ordinal);
        return (schemeEnd < 0 ? baseUrl : baseUrl[(schemeEnd + SchemeSeparator.Length)..]).TrimEnd('/');
    }

    // A period may be left out, and its end; a period without a start is malformed, never one that began long ago.
    private static ValidityPeriod ValidityPeriodOf(JsonElement trusted) =>
        Proto3Json.MemberOf(trusted, "validFor") is { } validFor
            ? new(validFor.GetProperty("start").GetDateTimeOffset(), Proto3Json.MemberOf(validFor, "end") is { } end ? end.GetDateTimeOffset() : DateTimeOffset.MaxValue)
            : ValidityPeriod.Always;
}
