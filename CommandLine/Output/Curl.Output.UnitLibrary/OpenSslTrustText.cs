using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// curl 8.21.0's OpenSSL-build <c>-v</c> lines for the trust a connection is set up with:
/// a port of the <c>SSL Trust</c> lines of <c>ossl_populate_x509_store</c> and
/// <c>ossl_load_trust_anchors</c> in <c>lib/vtls/openssl.c</c> on Linux and macOS (ADR-0085),
/// which curl.se's LibreSSL build also prints for a QUIC connect on Windows (ADR-0144).
/// </summary>
internal static class OpenSslTrustText
{
    /// <summary>Returns the lines for the trust.</summary>
    /// <param name="trust">The trust.</param>
    /// <returns>The lines, without the <c>* </c> prefix.</returns>
    internal static IReadOnlyList<string> Lines(TlsTrustEvent trust)
    {
        // ossl_init_ssl applies the cipher lists before it loads the trust anchors.
        string[] cipherLines = [.. CipherSelectionLines(trust)];
        if (!trust.VerifiesPeer)
        {
            return [.. cipherLines, "SSL Trust: peer verification disabled"];
        }

        if (trust.TrustAnchorsAlreadyNamed)
        {
            return cipherLines;
        }

        if (trust.TrustAnchorsFailedToLoad)
        {
            return [.. cipherLines, "SSL Trust Anchors:"];
        }

        var sources = TrustAnchorSources(trust);
        return [.. cipherLines, "SSL Trust Anchors:", .. sources.Count == 0 ? ["  no trust anchors configured"] : sources, .. RevocationListLines(trust)];
    }

    // ossl_load_trust_anchors loads --crlfile after the anchors and names it with one space less
    // (measured with curl 8.23.0, STD-449, BL-6710).
    private static IEnumerable<string> RevocationListLines(TlsTrustEvent trust)
    {
        if (trust.CertificateRevocationListFile is { } file)
        {
            yield return " CRLfile: " + file;
        }
    }

    private static IEnumerable<string> CipherSelectionLines(TlsTrustEvent trust)
    {
        if (trust.CipherSelection is { } ciphers)
        {
            yield return "Cipher selection: " + ciphers;
        }

        if (trust.Tls13CipherSelection is { } tls13Ciphers)
        {
            yield return "TLS 1.3 cipher selection: " + tls13Ciphers;
        }
    }

    // The Windows stores come before the file or blob (curl.se's build with --ca-native, measured, BL-1050), and an unusable CA file
    // beside them is still named, after the line that says it is passed over (measured with curl 8.24.0, ADR-1867).
    private static List<string> TrustAnchorSources(TlsTrustEvent trust)
    {
        string?[] sources =
        [
            trust.UsesWindowsSystemStores ? "  Native: Windows System Stores ROOT+CA" : null,
            trust.UnusableCaCertificatesIgnored ? "error setting certificate verify locations, continuing anyway" : null,
            CaCertificateFileOrBlobLine(trust),
            trust.CaCertificateDirectory is { } directory ? "  CApath: " + directory : null,
        ];
        return sources.OfType<string>().ToList();
    }

    // A blob overrides the file, as ossl_load_trust_anchors reads CURLOPT_CAINFO_BLOB first.
    private static string? CaCertificateFileOrBlobLine(TlsTrustEvent trust)
    {
        if (trust.HasCaCertificateBlob)
        {
            return "  CA Blob from configuration";
        }

        return trust.CaCertificateFile is { } file ? "  CAfile: " + file : null;
    }
}
