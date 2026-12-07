using System.Security.Cryptography;
using Curl.Extension.Abstractions;

namespace Curl.Extension.HttpCache;

/// <summary>
/// Who the transfer is to the server over TLS (EXT-163, ADR-1541): the client certificate <c>-E</c>/<c>--cert</c> and the
/// HTTPS proxy's <c>--proxy-cert</c> name. A server may answer a request differently for each, or refuse one without, so a
/// response fetched under one certificate is not reused for a request with another or none. A certificate (and its key) is
/// identified by its name, its type and a SHA-256 of the file's bytes, so a file replaced at the same path also misses.
/// The key's bytes only feed that hash, and no pass phrase is read.
/// </summary>
internal static class ClientCertificateIdentity
{
    private const string Unreadable = "unreadable";

    /// <summary>
    /// The origin's and the proxy's client certificate, one labelled line each, as credential material for
    /// <see cref="CacheKey"/>; <see langword="null" /> when the command line gave neither.
    /// </summary>
    /// <param name="certificates">The transfer's client certificates.</param>
    public static string? MaterialOf(ExtensionClientCertificates certificates)
    {
        string?[] lines =
        [
            Line("clientcert", certificates.Certificate, certificates.CertificateType, certificates.Key),
            Line("proxycert", certificates.ProxyCertificate, certificates.ProxyCertificateType, certificates.ProxyKey),
        ];
        var present = lines.OfType<string>().ToArray();
        return present.Length == 0 ? null : string.Join('\n', present);
    }

    private static string? Line(string label, string? certificate, string? type, string? key) =>
        certificate is null && key is null
            ? null
            : label + "=" + Describe(certificate) + ";type=" + type?.ToLowerInvariant() + ";key=" + Describe(key);

    private static string Describe(string? file) => file is null ? string.Empty : file + "@" + FingerprintOf(file);

    private static string FingerprintOf(string file)
    {
        try
        {
            return Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // A certificate named by an engine or a store (for example pkcs11:) or one that is not there has no file to read.
            return Unreadable;
        }
    }
}
