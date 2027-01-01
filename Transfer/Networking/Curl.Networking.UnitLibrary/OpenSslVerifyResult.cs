using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// Maps what <see cref="SslStream" /> found wrong with a server certificate to the OpenSSL
/// <c>X509_V_</c> code curl's OpenSSL build prints as <c>OpenSSL verify result</c>
/// (ADR-0085, amended by BL-404). Where the mapping is not known it answers
/// <see langword="null" /> rather than guess.
/// </summary>
internal static class OpenSslVerifyResult
{
    /// <summary><c>X509_V_OK</c>.</summary>
    internal const long Ok = 0;

    /// <summary>
    /// <c>X509_V_ERR_UNSPECIFIED</c>: what curl's OpenSSL build reports once its own host name
    /// check refused a certificate, whatever the chain's code (measured 2026-09-30, BL-661), and OpenSSL's own
    /// refusal under a name constraint it cannot decode (BL-6047).
    /// </summary>
    internal const long Unspecified = 1;

    /// <summary><c>X509_V_ERR_UNABLE_TO_GET_CRL</c>: no <c>--crlfile</c> list is from the certificate's issuer.</summary>
    internal const long UnableToGetCertificateRevocationList = 3;

    /// <summary><c>X509_V_ERR_CRL_SIGNATURE_FAILURE</c>.</summary>
    internal const long CertificateRevocationListSignatureFailure = 8;

    /// <summary><c>X509_V_ERR_CRL_NOT_YET_VALID</c>.</summary>
    internal const long CertificateRevocationListNotYetValid = 11;

    /// <summary><c>X509_V_ERR_CRL_HAS_EXPIRED</c>.</summary>
    internal const long CertificateRevocationListHasExpired = 12;

    /// <summary><c>X509_V_ERR_CERT_REVOKED</c>.</summary>
    internal const long CertificateRevoked = 23;

    /// <summary><c>X509_V_ERR_UNHANDLED_CRITICAL_CRL_EXTENSION</c>.</summary>
    internal const long UnhandledCriticalCrlExtension = 36;

    /// <summary><c>X509_V_ERR_DIFFERENT_CRL_SCOPE</c>.</summary>
    internal const long DifferentCrlScope = 44;

    /// <summary><c>X509_V_ERR_KEYUSAGE_NO_CRL_SIGN</c>.</summary>
    internal const long KeyUsageDoesNotIncludeCrlSigning = 35;

    /// <summary><c>X509_V_ERR_CERT_NOT_YET_VALID</c>.</summary>
    internal const long CertificateNotYetValid = 9;

    /// <summary><c>X509_V_ERR_CERT_HAS_EXPIRED</c>.</summary>
    internal const long CertificateHasExpired = 10;

    /// <summary><c>X509_V_ERR_CERT_SIGNATURE_FAILURE</c>.</summary>
    internal const long CertificateSignatureFailure = 7;

    /// <summary><c>X509_V_ERR_PATH_LENGTH_EXCEEDED</c>.</summary>
    internal const long PathLengthExceeded = 25;

    /// <summary><c>X509_V_ERR_PERMITTED_VIOLATION</c>.</summary>
    internal const long PermittedSubtreeViolation = 47;

    /// <summary><c>X509_V_ERR_EXCLUDED_VIOLATION</c>.</summary>
    internal const long ExcludedSubtreeViolation = 48;

    /// <summary><c>X509_V_ERR_UNSUPPORTED_CONSTRAINT_TYPE</c>.</summary>
    internal const long UnsupportedConstraintType = 51;

    /// <summary><c>X509_V_ERR_UNSUPPORTED_NAME_SYNTAX</c>.</summary>
    internal const long UnsupportedNameSyntax = 53;

    /// <summary><c>X509_V_ERR_EE_KEY_TOO_SMALL</c>: the server's own key is below the security level.</summary>
    internal const long ServerKeyTooWeak = 66;

    /// <summary><c>X509_V_ERR_CA_KEY_TOO_SMALL</c>: an issuer's key is below the security level.</summary>
    internal const long IssuerKeyTooWeak = 67;

    /// <summary><c>X509_V_ERR_CA_MD_TOO_WEAK</c>: a signature below the trust anchor's is below the security level.</summary>
    internal const long SignatureDigestTooWeak = 68;

    /// <summary><c>X509_V_ERR_INVALID_CA</c>.</summary>
    internal const long InvalidCaCertificate = 79;

    /// <summary><c>X509_V_ERR_DEPTH_ZERO_SELF_SIGNED_CERT</c>.</summary>
    internal const long DepthZeroSelfSignedCertificate = 18;

    /// <summary><c>X509_V_ERR_SELF_SIGNED_CERT_IN_CHAIN</c>.</summary>
    internal const long SelfSignedCertificateInChain = 19;

    /// <summary><c>X509_V_ERR_UNABLE_TO_GET_ISSUER_CERT</c>.</summary>
    internal const long UnableToGetIssuerCertificate = 2;

    /// <summary><c>X509_V_ERR_UNABLE_TO_GET_ISSUER_CERT_LOCALLY</c>.</summary>
    internal const long UnableToGetIssuerCertificateLocally = 20;

    private const X509ChainStatusFlags NameConstraintFlags = X509ChainStatusFlags.HasNotPermittedNameConstraint
        | X509ChainStatusFlags.HasExcludedNameConstraint | X509ChainStatusFlags.HasNotSupportedNameConstraint
        | UnsupportedConstraintTypeFlag | UnspecifiedErrorFlag;

    // Refusals no X509ChainStatusFlags value stands for: only CertificateNameConstraints gives them.
    private const X509ChainStatusFlags UnsupportedConstraintTypeFlag = (X509ChainStatusFlags)CertificateNameConstraints.UnsupportedConstraintType;

    private const X509ChainStatusFlags UnspecifiedErrorFlag = (X509ChainStatusFlags)CertificateNameConstraints.UnspecifiedError;

    private const X509ChainStatusFlags RefusedSubtreeFlags =
        X509ChainStatusFlags.HasNotPermittedNameConstraint | X509ChainStatusFlags.HasExcludedNameConstraint;

    /// <summary>
    /// Returns the code for a certificate <see cref="SslStream" /> checked.
    /// </summary>
    /// <param name="errors">
    /// What was found wrong, with the chain errors already cleared when the chain leads to a
    /// <c>--capath</c> root.
    /// </param>
    /// <param name="chain">The chain built for the certificate, if any.</param>
    /// <param name="now">The moment the certificate was checked.</param>
    /// <returns>
    /// <see cref="Ok" /> when the chain verified, even if the host name did not match (curl
    /// checks the name itself, after OpenSSL's verification); otherwise the code for the
    /// chain's status, or <see langword="null" /> when no certificate was sent or the status
    /// has no known code.
    /// </returns>
    internal static long? Of(SslPolicyErrors errors, X509Chain? chain, DateTimeOffset now)
    {
        if ((errors & SslPolicyErrors.RemoteCertificateNotAvailable) != 0)
        {
            return null;
        }

        if ((errors & SslPolicyErrors.RemoteCertificateChainErrors) == 0)
        {
            return Ok;
        }

        if (chain is null || chain.ChainElements.Count == 0)
        {
            return CertificateChainBuild.EndedAsUnspecified(chain) ? Unspecified : null;
        }

        var status = StatusOf(chain);
        var certificates = PathOf(chain);
        return OfChainStatus(status, chain.ChainElements.Count, IsAnyNotYetValid(certificates, now), ExceedsAPathLength(certificates));
    }

    /// <summary>
    /// A chain's combined status as OpenSSL's build sees it: .NET stops a chain at an
    /// intermediate the trust store lists (OpenSSL's partial-chain anchor) as partial and never checks
    /// its name constraints (47 or 48, STD-101; 53 for a CN holding a NUL, BL-5921) nor, on Linux, its dates, so both
    /// are checked here, and any fault left replaces the partial-chain flag (STD-551, ADR-1997). A platform engine that does check them may flag several CAs'
    /// refusals, or another CA's than the one OpenSSL stops at, so OpenSSL's one refusal replaces the
    /// platform's name-constraint flags (<see cref="KeepFirstNameConstraintRefusal" />, BL-5953, BL-5954).
    /// </summary>
    /// <param name="chain">The chain built for the server certificate.</param>
    /// <returns>Every status flag of the chain, combined, with at most OpenSSL's one name-constraint refusal.</returns>
    internal static X509ChainStatusFlags StatusOf(X509Chain chain)
    {
        var status = X509ChainStatusFlags.NoError;
        foreach (var chainStatus in chain.ChainStatus)
        {
            status |= chainStatus.Status;
        }

        if ((status & X509ChainStatusFlags.PartialChain) != 0 && OmittedOutOfDateIssuers(chain).Length > 0)
        {
            return (status & ~X509ChainStatusFlags.PartialChain) | X509ChainStatusFlags.NotTimeValid;
        }

        var isPartialAtListedCertificate =
            (status & (X509ChainStatusFlags.PartialChain | X509ChainStatusFlags.UntrustedRoot)) == X509ChainStatusFlags.PartialChain
            && ListsAChainCertificate(chain);
        return isPartialAtListedCertificate ? OfPartialChain(status, chain) : KeepFirstNameConstraintRefusal(status, chain);
    }

    // The faults OpenSSL checks a chain for once it could build it to a trust anchor.
    private const X509ChainStatusFlags FaultsOfTrustedChain = X509ChainStatusFlags.InvalidBasicConstraints
        | X509ChainStatusFlags.NotValidForUsage | X509ChainStatusFlags.NotSignatureValid | X509ChainStatusFlags.NotTimeValid | NameConstraintFlags;

    private static X509ChainStatusFlags OfPartialChain(X509ChainStatusFlags status, X509Chain chain)
    {
        status = WithNameConstraintViolation(status, CertificateNameConstraints.FindViolation(chain));
        if (IsOutOfDateUpToAnchor(chain))
        {
            status |= X509ChainStatusFlags.NotTimeValid;
        }

        return (status & FaultsOfTrustedChain) == 0 ? status : status & ~X509ChainStatusFlags.PartialChain;
    }

    /// <summary>
    /// Whether a certificate from the server's own up to the lowest one the trust store lists, that one included, is out of
    /// date, as OpenSSL checks them: .NET on Linux does not check the dates of the certificate a partial chain ends at (STD-551).
    /// </summary>
    /// <param name="chain">The chain built for the server certificate, one of whose certificates the trust store lists.</param>
    /// <returns><see langword="true" /> when one is expired or not valid yet at the moment the chain was built for.</returns>
    internal static bool IsOutOfDateUpToAnchor(X509Chain chain)
    {
        var moment = chain.ChainPolicy.VerificationTime.ToUniversalTime();
        return CertificatesOf(chain)
            .Take(ServerCertificateVerification.AnchorIndexOf(chain) + 1)
            .Any(certificate => IsOutOfDate(certificate, moment));
    }

    /// <summary>
    /// The certificates a platform chain engine left off the top of a partial chain, up to the lowest one the trust store
    /// lists, when one of them is out of date. macOS leaves an expired issuer out, where OpenSSL builds through it and
    /// refuses it for its dates (BL-7693).
    /// </summary>
    /// <param name="chain">A built chain.</param>
    /// <returns>
    /// The left-out certificates, the lowest first; empty when the issuers found end at no listed certificate, or all are in date.
    /// </returns>
    internal static X509Certificate2[] OmittedOutOfDateIssuers(X509Chain chain)
    {
        var listed = chain.ChainPolicy.CustomTrustStore;
        var candidates = listed.Concat(chain.ChainPolicy.ExtraStore).ToArray();
        var path = CertificatesOf(chain).ToList();
        var built = path.Count;
        while (path.Count > 0 && IssuerOutside(path, candidates) is { } issuer)
        {
            path.Add(issuer);
            if (listed.Any(certificate => IsSame(certificate, issuer)))
            {
                var omitted = path.Skip(built).ToArray();
                var moment = chain.ChainPolicy.VerificationTime.ToUniversalTime();
                return omitted.Any(certificate => IsOutOfDate(certificate, moment)) ? omitted : [];
            }
        }

        return [];
    }

    /// <summary>A chain's certificates with any out-of-date issuers the engine left out, the server's own first.</summary>
    /// <param name="chain">The chain.</param>
    /// <returns>Its certificates.</returns>
    internal static X509Certificate2[] PathOf(X509Chain chain) =>
        [.. CertificatesOf(chain), .. OmittedOutOfDateIssuers(chain)];

    // The certificate whose subject is the issuer of the path's last one, and which the path does not hold yet.
    private static X509Certificate2? IssuerOutside(List<X509Certificate2> path, X509Certificate2[] candidates) =>
        Array.Find(candidates, candidate =>
            candidate.SubjectName.RawData.AsSpan().SequenceEqual(path[^1].IssuerName.RawData)
            && !path.Exists(held => IsSame(held, candidate)));

    private static bool IsSame(X509Certificate2 first, X509Certificate2 second) =>
        first.RawDataMemory.Span.SequenceEqual(second.RawDataMemory.Span);

    private static bool IsOutOfDate(X509Certificate2 certificate, DateTime moment) =>
        certificate.NotBefore.ToUniversalTime() > moment || certificate.NotAfter.ToUniversalTime() < moment;

    /// <summary>
    /// OpenSSL stops at the first name it refuses, but a platform chain engine keeps no order among the
    /// refusals it flags and may flag another one than OpenSSL's. A chain flagged with a subtree refusal
    /// (47 or 48) is given the flag for the refusal OpenSSL meets first in place of every
    /// name-constraint flag (BL-5953, BL-5954). A chain flagged only
    /// <see cref="X509ChainStatusFlags.HasNotSupportedNameConstraint" />, which stands for several OpenSSL
    /// errors, is given 51's flag instead when that first refusal is an unsupported constraint type
    /// (BL-6059).
    /// </summary>
    /// <param name="status">Every status flag of the chain, combined.</param>
    /// <param name="chain">The chain built for the server certificate.</param>
    /// <returns>
    /// The status with one name-constraint flag; or unchanged when no subtree or unsupported-constraint
    /// refusal is flagged, when <see cref="CertificateNameConstraints.FindViolation(X509Chain, bool)" />
    /// finds no violation, or when no subtree refusal is flagged and it finds another violation than an
    /// unsupported constraint type.
    /// </returns>
    internal static X509ChainStatusFlags KeepFirstNameConstraintRefusal(X509ChainStatusFlags status, X509Chain chain)
    {
        if ((status & (RefusedSubtreeFlags | X509ChainStatusFlags.HasNotSupportedNameConstraint)) == 0)
        {
            return status;
        }

        var violation = CertificateNameConstraints.FindViolation(chain);
        var replacesFlags = (status & RefusedSubtreeFlags) != 0 || violation == CertificateNameConstraints.UnsupportedConstraintType;
        return replacesFlags ? WithNameConstraintViolation(status, violation) : status;
    }

    /// <summary>
    /// Replaces a chain's name-constraint flags with the one violation OpenSSL reports.
    /// </summary>
    /// <param name="status">Every status flag the platform's chain engine gave, combined.</param>
    /// <param name="violation">
    /// What <see cref="CertificateNameConstraints.FindViolation(X509Chain, bool)" /> found: its value is its
    /// <see cref="X509ChainStatusFlags" /> value, for both are Windows' <c>CERT_TRUST_</c> error bits.
    /// </param>
    /// <returns>The new status; <paramref name="status" /> unchanged when <paramref name="violation" /> is 0.</returns>
    internal static X509ChainStatusFlags WithNameConstraintViolation(X509ChainStatusFlags status, int violation) =>
        violation == 0 ? status : (status & ~NameConstraintFlags) | (X509ChainStatusFlags)violation;

    private static bool ListsAChainCertificate(X509Chain chain) =>
        chain.ChainElements.Cast<X509ChainElement>().Any(element =>
            chain.ChainPolicy.CustomTrustStore.Any(listed => listed.RawDataMemory.Span.SequenceEqual(element.Certificate.RawDataMemory.Span)));

    /// <summary>
    /// Returns the code for a chain's combined status. OpenSSL reports a chain it cannot trust
    /// before it checks validity dates, so a trust error wins over a date error: curl 8.18.0's
    /// OpenSSL build printed 18 for an expired self-signed certificate and 20 for an expired
    /// leaf of an untrusted issuer, and 10 only once <c>--cacert</c> trusted them (measured
    /// 2026-09-30, BL-661 Notes; BL-150 measured the same).
    /// </summary>
    /// <param name="status">Every status flag of the chain, combined.</param>
    /// <param name="chainLength">How many certificates the chain holds.</param>
    /// <param name="anyNotYetValid">Whether a certificate in it is not valid yet.</param>
    /// <param name="pathLengthExceeded">
    /// Whether a CA in it has more intermediates below it than its path length constraint allows
    /// (<see cref="ExceedsAPathLength" />).
    /// </param>
    /// <returns>The code, or <see langword="null" /> when the status has no known code.</returns>
    internal static long? OfChainStatus(X509ChainStatusFlags status, int chainLength, bool anyNotYetValid, bool pathLengthExceeded = false)
    {
        if ((status & X509ChainStatusFlags.UntrustedRoot) != 0)
        {
            return chainLength == 1 ? DepthZeroSelfSignedCertificate : SelfSignedCertificateInChain;
        }

        if ((status & X509ChainStatusFlags.PartialChain) != 0)
        {
            return UnableToGetIssuerCertificateLocally;
        }

        return OfTrustedChainFault(status, pathLengthExceeded, anyNotYetValid);
    }

    private static long? OfValidity(X509ChainStatusFlags status, bool anyNotYetValid) =>
        (status & X509ChainStatusFlags.NotTimeValid) != 0
            ? anyNotYetValid ? CertificateNotYetValid : CertificateHasExpired
            : null;

    /// <summary>
    /// Returns the code for what OpenSSL finds wrong with a chain it could build to a trusted
    /// root: its <c>check_chain_extensions</c> finds an issuer
    /// that may not act as a CA (79) or whose path length is exceeded (25), then <c>internal_verify</c> a signature
    /// that does not verify (7) or a date (9 or 10), and last
    /// <c>check_name_constraints</c> a name outside a permitted subtree (47), inside an excluded one
    /// (48), of a syntax (53) or a constraint type (51) it cannot check, or under a constraint it cannot
    /// decode (1) (BL-5104; the order measured with curl 8.24.0, STD-551, ADR-1997). .NET reports both 79 and 25 as <see cref="X509ChainStatusFlags.InvalidBasicConstraints" />,
    /// and 53 as <see cref="X509ChainStatusFlags.HasNotSupportedNameConstraint" />, which it also sets for
    /// OpenSSL's other unsupported-constraint errors; 53 is answered for that flag (ADR-1383), so
    /// <see cref="StatusOf" /> first replaces it with 51's flag where it finds that refusal (BL-6059).
    /// </summary>
    /// <param name="status">Every status flag of the chain, combined.</param>
    /// <param name="pathLengthExceeded">Whether a CA in the chain has its path length exceeded.</param>
    /// <param name="anyNotYetValid">Whether a certificate in it is not valid yet.</param>
    /// <returns>The code, or <see langword="null" /> when none of those flags is set.</returns>
    internal static long? OfTrustedChainFault(X509ChainStatusFlags status, bool pathLengthExceeded, bool anyNotYetValid)
    {
        if ((status & X509ChainStatusFlags.InvalidBasicConstraints) != 0)
        {
            return pathLengthExceeded ? PathLengthExceeded : InvalidCaCertificate;
        }

        return (status & X509ChainStatusFlags.NotSignatureValid) != 0
            ? CertificateSignatureFailure
            : OfValidity(status, anyNotYetValid) ?? OfNameConstraints(status);
    }

    private static long? OfNameConstraints(X509ChainStatusFlags status)
    {
        if ((status & X509ChainStatusFlags.HasNotPermittedNameConstraint) != 0)
        {
            return PermittedSubtreeViolation;
        }

        if ((status & X509ChainStatusFlags.HasExcludedNameConstraint) != 0)
        {
            return ExcludedSubtreeViolation;
        }

        return (status & X509ChainStatusFlags.HasNotSupportedNameConstraint) != 0 ? UnsupportedNameSyntax : OfUncomparedNameConstraints(status);
    }

    private static long? OfUncomparedNameConstraints(X509ChainStatusFlags status)
    {
        if ((status & UnsupportedConstraintTypeFlag) != 0)
        {
            return UnsupportedConstraintType;
        }

        return (status & UnspecifiedErrorFlag) != 0 ? Unspecified : null;
    }

    /// <summary>
    /// Whether a CA in a chain has more intermediate certificates below it than its basic
    /// constraints' path length allows, as OpenSSL's <c>check_chain_extensions</c> counts them:
    /// a self-issued intermediate (subject equal to issuer) is left out of the count.
    /// </summary>
    /// <param name="certificates">The chain's certificates, the server's own first.</param>
    /// <returns><see langword="true" /> when a path length is exceeded.</returns>
    internal static bool ExceedsAPathLength(IReadOnlyList<X509Certificate2> certificates)
    {
        var intermediates = 0;
        for (var depth = 1; depth < certificates.Count; depth++)
        {
            if (IsExceededBy(certificates[depth], intermediates))
            {
                return true;
            }

            if (!IsSelfIssued(certificates[depth]))
            {
                intermediates++;
            }
        }

        return false;
    }

    private static bool IsExceededBy(X509Certificate2 certificate, int intermediates)
    {
        var constraints = certificate.Extensions.OfType<X509BasicConstraintsExtension>().FirstOrDefault();
        return constraints is { CertificateAuthority: true, HasPathLengthConstraint: true }
            && intermediates > constraints.PathLengthConstraint;
    }

    /// <summary>Whether a certificate's subject is its issuer, as OpenSSL's <c>EXFLAG_SI</c> marks it.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns><see langword="true" /> when it is self-issued.</returns>
    internal static bool IsSelfIssued(X509Certificate2 certificate) =>
        certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData);

    /// <summary>The certificates of a built chain, the server's own first.</summary>
    /// <param name="chain">The chain.</param>
    /// <returns>Its certificates.</returns>
    internal static X509Certificate2[] CertificatesOf(X509Chain chain) =>
        [.. chain.ChainElements.Select(element => element.Certificate)];

    /// <summary>Whether a certificate of a chain is not valid yet.</summary>
    /// <param name="certificates">The chain's certificates.</param>
    /// <param name="now">The moment they are checked for.</param>
    /// <returns><see langword="true" /> when one starts later.</returns>
    internal static bool IsAnyNotYetValid(IReadOnlyList<X509Certificate2> certificates, DateTimeOffset now) =>
        certificates.Any(certificate => certificate.NotBefore.ToUniversalTime() > now.UtcDateTime);
}
