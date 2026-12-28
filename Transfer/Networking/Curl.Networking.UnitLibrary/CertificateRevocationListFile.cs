using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The certificate revocation lists of a <c>--crlfile</c>, and the check curl's OpenSSL build
/// makes with them (ADR-0197, BL-609). curl loads the file with <c>X509_load_crl_file</c>
/// (PEM) and verifies with <c>X509_V_FLAG_CRL_CHECK | X509_V_FLAG_CRL_CHECK_ALL</c>, so every
/// certificate of the chain, the root included, needs a list from its issuer. The BCL cannot
/// hand a list to <see cref="X509Chain" />, so the check is made here on the chain
/// <see cref="X509Chain" /> built: each certificate, from the server's own to the root, is
/// checked as OpenSSL's <c>check_crl</c> and <c>cert_crl</c> do, and the first failure is the
/// verify result curl prints. curl's Schannel build ignores <c>--crlfile</c> (measured,
/// BL-609), so only the OpenSSL build loads one. With the check on, OpenSSL's hashed directory
/// lookup also supplies the <c>&lt;issuer hash&gt;.r&lt;n&gt;</c> lists of the <c>--capath</c> or
/// <c>SSL_CERT_DIR</c> directories (<see cref="LookingAlsoIn" />, ADR-1484, STD-233).
/// </summary>
internal sealed class CertificateRevocationListFile
{
    private const string PemLabel = "X509 CRL";

    private readonly IReadOnlyList<CertificateRevocationList> _lists;

    private readonly IReadOnlyList<string> _hashedDirectories;

    private CertificateRevocationListFile(IReadOnlyList<CertificateRevocationList> lists, IReadOnlyList<string> hashedDirectories)
    {
        _lists = lists;
        _hashedDirectories = hashedDirectories;
    }

    /// <summary>
    /// Reads every PEM <c>X509 CRL</c> block of the file; any other text and any other block
    /// are passed over, as OpenSSL's PEM reader passes them.
    /// </summary>
    /// <param name="path">The <c>--crlfile</c> path.</param>
    /// <returns>The lists.</returns>
    /// <exception cref="CertificateRevocationListFileException">
    /// The file cannot be read, holds no list, or holds a list that does not decode: curl's exit 82.
    /// </exception>
    public static CertificateRevocationListFile Load(string path)
    {
        try
        {
            var lists = new List<CertificateRevocationList>();
            DecodeInto(lists, PathAsGivenFiles.ForProcess.ReadAllText(path));
            return new CertificateRevocationListFile(lists, []);
        }
        catch (Exception exception) when (IsUnusableListFile(exception))
        {
            throw new CertificateRevocationListFileException(path, exception);
        }
    }

    /// <summary>
    /// The same lists, with those of hashed CA directories looked up beside them as each
    /// certificate is checked, as OpenSSL's <c>by_dir.c</c> lookup does: in each directory the
    /// files <c>&lt;issuer hash&gt;.r0</c>, <c>.r1</c> and on, until one is missing or does not
    /// load; the next directory is read only while no list from the issuer is held.
    /// </summary>
    /// <param name="hashedDirectories">The <c>--capath</c> or <c>SSL_CERT_DIR</c> directories, in order.</param>
    /// <returns>The lists and the directories.</returns>
    public CertificateRevocationListFile LookingAlsoIn(IReadOnlyList<string> hashedDirectories) =>
        new(_lists, hashedDirectories);

    /// <summary>
    /// Checks every certificate of a verified chain against the lists, the server's own first.
    /// </summary>
    /// <param name="chain">The chain built for the server certificate, ending at its root.</param>
    /// <param name="now">The moment the lists' dates are checked against.</param>
    /// <returns>
    /// <see langword="null" /> when no certificate is refused; otherwise the OpenSSL verify
    /// result of the first refusal (<see cref="OpenSslVerifyResult" />).
    /// </returns>
    public long? FirstRefusal(X509Chain chain, DateTimeOffset now)
    {
        var elements = chain.ChainElements;
        var last = elements[^1].Certificate;
        if (last.SubjectName.RawData.AsSpan().SequenceEqual(last.IssuerName.RawData))
        {
            return FirstRefusalOfCertificates(elements, now);
        }

        // OpenSSL builds no partial chain: an anchor that is not self-signed leaves the chain
        // without its issuer before any list is read (measured with curl 8.18.0, STD-180).
        return OpenSslVerifyResult.UnableToGetIssuerCertificate;
    }

    private long? FirstRefusalOfCertificates(X509ChainElementCollection elements, DateTimeOffset now)
    {
        for (var depth = 0; depth < elements.Count; depth++)
        {
            var issuer = elements[Math.Min(depth + 1, elements.Count - 1)].Certificate;
            if (Refusal(elements[depth].Certificate, issuer, now) is { } refusal)
            {
                return refusal;
            }
        }

        return null;
    }

    /// <summary>
    /// Checks one certificate as OpenSSL's <c>check_crl</c> and <c>cert_crl</c> do: a list
    /// from its issuer must be found (of those valid at <paramref name="now" />, else of all,
    /// the one with the newest <c>thisUpdate</c>, a <c>--crlfile</c> list before a directory's
    /// on a tie), the issuer's key usage, if it has one, must allow CRL signing, the list must be
    /// valid at <paramref name="now" /> and signed by the issuer, and must not name the
    /// certificate's serial number.
    /// </summary>
    /// <param name="certificate">The certificate checked.</param>
    /// <param name="issuer">Its issuer, the next certificate of the chain, or itself for the root.</param>
    /// <param name="now">The moment the list's dates are checked against.</param>
    /// <returns><see langword="null" /> to accept, otherwise the OpenSSL verify result.</returns>
    internal long? Refusal(X509Certificate2 certificate, X509Certificate2 issuer, DateTimeOffset now)
    {
        var distributionPoints = ServerCertificateVerification.CrlDistributionPointUris(certificate);
        var list = BestListFor(certificate, issuer, distributionPoints, now);
        if (list is null)
        {
            return OpenSslVerifyResult.UnableToGetCertificateRevocationList;
        }

        if (!AllowsSigningRevocationLists(issuer))
        {
            return OpenSslVerifyResult.KeyUsageDoesNotIncludeCrlSigning;
        }

        return DateRefusal(list, now) ?? SignatureOrRevocationRefusal(list, certificate, issuer, distributionPoints);
    }

    // OpenSSL's get_crl_sk: an indirect list, a delta list and a list whose authority key identifier
    // names another key than the issuer's are never candidates (STD-312); then no unhandled critical
    // extension, in scope, valid now and the newest thisUpdate win, in that order.
    private CertificateRevocationList? BestListFor(X509Certificate2 certificate, X509Certificate2 issuer, IReadOnlyList<Uri> distributionPoints, DateTimeOffset now) =>
        ListsFromTheIssuerOf(certificate)
            .Where(candidate => !candidate.IsIndirect && !candidate.IsDelta && candidate.AuthorityKeyFits(issuer))
            .OrderByDescending(candidate => !candidate.HasUnhandledCriticalExtension)
            .ThenByDescending(candidate => candidate.CoversScopeOf(certificate, distributionPoints))
            .ThenByDescending(candidate => DateRefusal(candidate, now) is null)
            .ThenByDescending(candidate => candidate.ThisUpdate)
            .FirstOrDefault();

    private static long? SignatureOrRevocationRefusal(CertificateRevocationList list, X509Certificate2 certificate, X509Certificate2 issuer, IReadOnlyList<Uri> distributionPoints)
    {
        if (!list.IsSignedBy(issuer, anotherMaskHashVerifies: true))
        {
            return OpenSslVerifyResult.CertificateRevocationListSignatureFailure;
        }

        if (list.HasUnhandledCriticalExtension)
        {
            return OpenSslVerifyResult.UnhandledCriticalCrlExtension;
        }

        if (!list.CoversScopeOf(certificate, distributionPoints))
        {
            return OpenSslVerifyResult.DifferentCrlScope;
        }

        return list.Revokes(certificate) ? OpenSslVerifyResult.CertificateRevoked : null;
    }

    private static long? DateRefusal(CertificateRevocationList list, DateTimeOffset now)
    {
        if (list.ThisUpdate > now)
        {
            return OpenSslVerifyResult.CertificateRevocationListNotYetValid;
        }

        // OpenSSL's X509_cmp_time counts a nextUpdate equal to the moment as already past.
        return list.NextUpdate <= now ? OpenSslVerifyResult.CertificateRevocationListHasExpired : null;
    }

    private static bool AllowsSigningRevocationLists(X509Certificate2 issuer) =>
        issuer.Extensions.OfType<X509KeyUsageExtension>().FirstOrDefault() is not { } keyUsage
        || keyUsage.KeyUsages.HasFlag(X509KeyUsageFlags.CrlSign);

    // The --crlfile's lists from the certificate's issuer, then the hashed directories'.
    private List<CertificateRevocationList> ListsFromTheIssuerOf(X509Certificate2 certificate)
    {
        var held = _lists.Where(list => list.CoversCertificatesIssuedFor(certificate)).ToList();
        var issuerHash = OpenSslSubjectNameHash.Of(certificate.IssuerName);
        foreach (var directory in _hashedDirectories)
        {
            held.AddRange(ReadHashedLists(directory, issuerHash).Where(list => list.CoversCertificatesIssuedFor(certificate)));
            if (held.Count > 0)
            {
                break;
            }
        }

        return held;
    }

    private static List<CertificateRevocationList> ReadHashedLists(string directory, string issuerHash)
    {
        var lists = new List<CertificateRevocationList>();
        var number = 0;
        while (TryDecodeInto(lists, Path.Combine(directory, $"{issuerHash}.r{number}")))
        {
            number++;
        }

        return lists;
    }

    // False for a file that is missing or does not load; the lists decoded before a bad block
    // stay, as X509_load_crl_file has added them to the store by then.
    private static bool TryDecodeInto(List<CertificateRevocationList> lists, string path)
    {
        try
        {
            DecodeInto(lists, PathAsGivenFiles.ForProcess.ReadAllText(path));
            return true;
        }
        catch (Exception exception) when (IsUnusableListFile(exception))
        {
            return false;
        }
    }

    internal static bool IsUnusableListFile(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or AsnContentException or CryptographicException;

    private static void DecodeInto(List<CertificateRevocationList> lists, string pem)
    {
        var before = lists.Count;
        var rest = pem.AsMemory();
        while (PemEncoding.TryFind(rest.Span, out var fields))
        {
            if (rest.Span[fields.Label].SequenceEqual(PemLabel))
            {
                lists.Add(CertificateRevocationList.Decode(Convert.FromBase64String(rest.Span[fields.Base64Data].ToString())));
            }

            rest = rest[fields.Location.End..];
        }

        if (lists.Count == before)
        {
            throw new CryptographicException("The file holds no certificate revocation list.");
        }
    }
}
