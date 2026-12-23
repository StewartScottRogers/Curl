using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Curl.Networking;

/// <summary>
/// Reads the certificates of a <c>--cert</c> PEM text as OpenSSL's <c>SSL_CTX_use_certificate_chain_file</c> does, block by
/// block: a block that does not load, or a certificate whose key is below the security level, fails the whole file with
/// OpenSSL's error for it (measured with curl 8.24.0 on OpenSSL 4.1.1, ADR-1734, ADR-1735).
/// </summary>
internal static class PemClientCertificateChain
{
    private const string BeginPrefix = "-----BEGIN ";

    private const string EndPrefix = "-----END ";

    private const string LabelSuffix = "-----";

    // The labels PEM_read_bio_X509 takes for a certificate; PEM_read_bio_X509_AUX, which reads the first, takes one more.
    private static readonly string[] CertificateLabels = ["CERTIFICATE", "X509 CERTIFICATE"];

    private const string TrustedCertificateLabel = "TRUSTED CERTIFICATE";

    /// <summary>Reads every certificate of a PEM text, the client's own first.</summary>
    /// <param name="text">The text; what is outside its blocks, and blocks of other labels, are passed over.</param>
    /// <param name="securityLevel">The OpenSSL security level each certificate's key must reach, 0 for none.</param>
    /// <returns>The certificates as PEM, or the OpenSSL error string for the first fault.</returns>
    internal static (string? CertificatePem, string? OpenSslError) Read(string text, int securityLevel)
    {
        var lines = new Queue<string>(text.Split('\n').Select(line => line.TrimEnd()));
        var certificates = new StringBuilder();
        while (NextLabel(lines) is { } label)
        {
            var (certificatePem, error) = ReadBlock(lines, label, certificates.Length == 0, securityLevel);
            if (error is not null)
            {
                return (null, error);
            }

            certificates.Append(certificatePem);
        }

        return certificates.Length == 0 ? (null, TlsFailureMessages.OpenSslNoStartLine) : (certificates.ToString(), null);
    }

    // The certificate of a block, or neither a certificate nor an error for a block of another label.
    private static (string? CertificatePem, string? OpenSslError) ReadBlock(Queue<string> lines, string label, bool isFirst, int securityLevel)
    {
        var (contents, hasHeader, error) = ReadContents(lines, label);
        if (error is not null || !IsCertificate(label, isFirst))
        {
            return (null, error);
        }

        return hasHeader ? (null, TlsFailureMessages.OpenSslNotProcType) : ReadCertificate(contents!, isFirst, securityLevel);
    }

    private static bool IsCertificate(string label, bool isFirst) =>
        CertificateLabels.Contains(label) || (isFirst && label == TrustedCertificateLabel);

    // The label of the next BEGIN line, or null at the end of the text.
    private static string? NextLabel(Queue<string> lines)
    {
        while (lines.TryDequeue(out var line))
        {
            if (line.Length >= BeginPrefix.Length + LabelSuffix.Length
                && line.StartsWith(BeginPrefix, StringComparison.Ordinal)
                && line.EndsWith(LabelSuffix, StringComparison.Ordinal))
            {
                return line[BeginPrefix.Length..^LabelSuffix.Length];
            }
        }

        return null;
    }

    // The decoded contents up to the END line, which must name the same label. What comes before a blank line is the
    // block's header, such as an encrypted key's; a certificate may have none.
    private static (byte[]? Contents, bool HasHeader, string? OpenSslError) ReadContents(Queue<string> lines, string label)
    {
        var base64 = new StringBuilder();
        var hasHeader = false;
        string? line;
        while (lines.TryDequeue(out line) && !line.StartsWith(EndPrefix, StringComparison.Ordinal))
        {
            if (line.Length == 0)
            {
                hasHeader |= base64.Length > 0;
                base64.Clear();
            }

            base64.Append(line);
        }

        var (contents, error) = line == EndPrefix + label + LabelSuffix ? Decode(base64.ToString()) : (null, TlsFailureMessages.OpenSslBadEndLine);
        return (contents, hasHeader, error);
    }

    private static (byte[]? Contents, string? OpenSslError) Decode(string base64)
    {
        try
        {
            var contents = Convert.FromBase64String(base64);
            return contents.Length == 0 ? (null, TlsFailureMessages.OpenSslNoError) : (contents, null);
        }
        catch (FormatException)
        {
            return (null, TlsFailureMessages.OpenSslBadBase64Decode);
        }
    }

    // OpenSSL ignores what follows the certificate in its block, as it does a TRUSTED CERTIFICATE's trust settings.
    private static (string? CertificatePem, string? OpenSslError) ReadCertificate(byte[] contents, bool isFirst, int securityLevel)
    {
        if (CertificateFramingError.Of(contents, out var length) is { } framingError)
        {
            return (null, framingError);
        }

        try
        {
            using var certificate = X509CertificateLoader.LoadCertificate(contents.AsSpan(0, length));
            return CertificateSecurityLevel.OfKey(certificate) >= securityLevel ? (certificate.ExportCertificatePem() + "\n", null)
                : (null, isFirst ? TlsFailureMessages.OpenSslClientKeyTooSmall : TlsFailureMessages.OpenSslIssuerKeyTooSmall);
        }
        catch (CryptographicException)
        {
            return (null, TlsFailureMessages.OpenSslWrongTag);
        }
    }
}
