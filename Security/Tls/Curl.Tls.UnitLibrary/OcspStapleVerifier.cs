using System.Formats.Asn1;
using System.Security.Cryptography;

namespace Curl.Tls;

/// <summary>
/// Checks an OCSP response (RFC 6960) for a server certificate the way curl's OpenSSL build
/// checks a stapled one for <c>--cert-status</c>, in its order: the response parses and is
/// <c>successful</c>; the leaf's issuer, a certificate of that name whose key signed the leaf, is in the
/// server's chain; the responder's signature
/// verifies, and the responder is the issuer or a currently valid certificate the issuer
/// signed with <c>id-kp-OCSPSigning</c>; a <c>SingleResponse</c> names the leaf by a SHA-1
/// <c>CertID</c>; its status is good; and <c>thisUpdate</c> and <c>nextUpdate</c> hold at the
/// given time with OpenSSL's five minutes' leeway (<c>OCSP_check_validity</c>), <c>thisUpdate</c>
/// being at most four days old whatever <c>nextUpdate</c> says (curl 8.24.0, ADR-1823).
/// <see cref="VerifyForSchannelRevocationCheck" /> differs in eight rules, as curl's
/// Schannel build does: it accepts a delegated responder that is not yet valid, it
/// refuses one that names CRL distribution points without <c>id-pkix-ocsp-nocheck</c>, and
/// it takes neither an RSASSA-PSS signature whose MGF1 hash differs from its hash nor an
/// Ed25519 signature as verified, it does not refuse a <c>thisUpdate</c> in the future or of any age,
/// it takes a response signed with <c>md5WithRSAEncryption</c> (ADR-1548), and it accepts an
/// <c>id-kp-OCSPSigning</c> responder the issuer did not sign when the caller's chain builder
/// takes it to a trust anchor (ADR-1559).
/// </summary>
public static class OcspStapleVerifier
{
    private static readonly TimeSpan Leeway = TimeSpan.FromMinutes(5);

    // How old a stapled response may be for --cert-status, with no leeway (measured with curl 8.24.0, ADR-1823).
    private static readonly TimeSpan MaximumAge = TimeSpan.FromDays(4);

    /// <summary>
    /// Checks <paramref name="ocspResponse" /> for the leaf of <paramref name="serverCertificates" /> at
    /// <paramref name="now" /> as <c>--cert-status</c> does: a delegated responder must be valid at that time.
    /// </summary>
    /// <param name="ocspResponse">The DER <c>OCSPResponse</c> the server stapled, or <see langword="null" /> when it stapled none.</param>
    /// <param name="serverCertificates">The server's DER certificates, leaf first.</param>
    /// <param name="now">The time to judge a delegated responder's validity, <c>thisUpdate</c> and <c>nextUpdate</c> against.</param>
    /// <returns>The outcome; only <see cref="OcspStapleStatus.Good" /> passes.</returns>
    /// <exception cref="ArgumentException"><paramref name="serverCertificates" /> is empty.</exception>
    public static OcspStapleOutcome Verify(byte[]? ocspResponse, IReadOnlyList<byte[]> serverCertificates, DateTimeOffset now) =>
        VerifyResponse(ocspResponse, serverCertificates, now, forSchannel: false, chainsResponderToTrustAnchor: null);

    /// <summary>
    /// Checks <paramref name="ocspResponse" /> as <see cref="Verify" /> does, but for the Schannel build's
    /// revocation check: a delegated responder not yet valid at <paramref name="now" /> is accepted; an
    /// expired one is still refused. A delegated responder that names CRL distribution points and lacks
    /// <c>id-pkix-ocsp-nocheck</c> is refused too, listed on its CRL or not: its own revocation would need
    /// checking, and the Schannel build takes no answer from it (ADR-1488). A responder whose issuer is not
    /// the issuer of the certificate asked about is accepted when it names <c>id-kp-OCSPSigning</c> and
    /// <paramref name="chainsResponderToTrustAnchor" /> chains it to a trust anchor, as CryptoAPI accepts a
    /// responder delegated by the <c>--cacert</c> root rather than by the intermediate (ADR-1559, STD-341).
    /// </summary>
    /// <param name="ocspResponse">The DER <c>OCSPResponse</c>, stapled or fetched, or <see langword="null" /> when there is none.</param>
    /// <param name="serverCertificates">DER certificates: the one asked about first, among them its issuer.</param>
    /// <param name="now">The time to judge a delegated responder's expiry, <c>thisUpdate</c> and <c>nextUpdate</c> against.</param>
    /// <param name="chainsResponderToTrustAnchor">
    /// Given a responder's DER certificate and the DER certificates the response carries, whether it chains
    /// for OCSP signing to a certificate the connection trusts; <see langword="null" /> to accept only a
    /// responder the issuer signed.
    /// </param>
    /// <returns>The outcome; only <see cref="OcspStapleStatus.Good" /> passes.</returns>
    /// <exception cref="ArgumentException"><paramref name="serverCertificates" /> is empty.</exception>
    public static OcspStapleOutcome VerifyForSchannelRevocationCheck(
        byte[]? ocspResponse,
        IReadOnlyList<byte[]> serverCertificates,
        DateTimeOffset now,
        Func<byte[], IReadOnlyList<byte[]>, bool>? chainsResponderToTrustAnchor = null) =>
        VerifyResponse(ocspResponse, serverCertificates, now, forSchannel: true, chainsResponderToTrustAnchor);

    private static OcspStapleOutcome VerifyResponse(
        byte[]? ocspResponse,
        IReadOnlyList<byte[]> serverCertificates,
        DateTimeOffset now,
        bool forSchannel,
        Func<byte[], IReadOnlyList<byte[]>, bool>? chainsResponderToTrustAnchor)
    {
        ArgumentNullException.ThrowIfNull(serverCertificates);
        if (serverCertificates.Count == 0)
        {
            throw new ArgumentException("The server's chain must hold its leaf certificate.", nameof(serverCertificates));
        }

        if (ocspResponse is null || ocspResponse.Length == 0)
        {
            return new OcspStapleOutcome(OcspStapleStatus.NoResponse);
        }

        try
        {
            return Check(ocspResponse, serverCertificates, now, forSchannel, chainsResponderToTrustAnchor);
        }
        catch (AsnContentException)
        {
            return new OcspStapleOutcome(OcspStapleStatus.Malformed);
        }
    }

    private static OcspStapleOutcome Check(
        byte[] ocspResponse,
        IReadOnlyList<byte[]> serverCertificates,
        DateTimeOffset now,
        bool forSchannel,
        Func<byte[], IReadOnlyList<byte[]>, bool>? chainsResponderToTrustAnchor)
    {
        OcspBasicResponse? basic = OcspBasicResponse.Read(ocspResponse, forSchannel, out int responseStatus);
        if (basic is null)
        {
            return new OcspStapleOutcome(OcspStapleStatus.Unsuccessful, responseStatus);
        }

        OcspCertificateFields leaf = OcspCertificateFields.Read(serverCertificates[0]);
        OcspCertificateFields? issuer = FindIssuer(leaf, serverCertificates);
        if (issuer is null)
        {
            return new OcspStapleOutcome(OcspStapleStatus.IssuerNotFound);
        }

        if (CheckResponder(basic, issuer, now, forSchannel, chainsResponderToTrustAnchor) is { } responderProblem)
        {
            return new OcspStapleOutcome(responderProblem);
        }

        return Judge(FindSingleResponse(basic, leaf, issuer), now, forSchannel);
    }

    /// <summary>
    /// Whether the response that names the leaf is current, then its status: curl 8.24.0 reports an expired response before it reads
    /// its status (ADR-1795). For Schannel a status other than good comes first.
    /// </summary>
    private static OcspStapleOutcome Judge(OcspSingleResponse? single, DateTimeOffset now, bool forSchannel)
    {
        if (single is null)
        {
            return new OcspStapleOutcome(OcspStapleStatus.CertificateNotFound);
        }

        OcspStapleOutcome status = single.Status == OcspStapleStatus.Good ? new(OcspStapleStatus.Good) : new(single.Status, single.RevocationReason);
        bool statusComesFirst = forSchannel && !status.IsGood;
        return statusComesFirst || IsCurrent(single, now, forSchannel) ? status : new OcspStapleOutcome(OcspStapleStatus.Expired);
    }

    /// <summary>
    /// The certificate in the chain that issued the leaf: its subject is the leaf's issuer and its key verifies
    /// the leaf's signature; a self-signed leaf is its own. A look-alike with the issuer's name but another key,
    /// which a server can send beside its real chain, is passed over, so it cannot vouch for a staple it signed (STD-325).
    /// </summary>
    private static OcspCertificateFields? FindIssuer(OcspCertificateFields leaf, IReadOnlyList<byte[]> serverCertificates)
    {
        foreach (byte[] certificate in serverCertificates)
        {
            OcspCertificateFields candidate = OcspCertificateFields.Read(certificate);
            if (IssuedLeaf(candidate, leaf))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Whether <paramref name="candidate" /> is named as the leaf's issuer and its key signed the leaf; the check proves issuance only, so it knows every algorithm the response check might.</summary>
    private static bool IssuedLeaf(OcspCertificateFields candidate, OcspCertificateFields leaf) =>
        candidate.Subject.AsSpan().SequenceEqual(leaf.Issuer)
        && Verifies(candidate.PublicKey, leaf.SignatureAlgorithm, leaf.TbsCertificate, leaf.Signature, forSchannel: false, takesMd5WithRsa: true);

    private static OcspSingleResponse? FindSingleResponse(OcspBasicResponse basic, OcspCertificateFields leaf, OcspCertificateFields issuer)
    {
        foreach (OcspSingleResponse response in basic.Responses)
        {
            if (NamesCertificate(response, leaf, issuer))
            {
                return response;
            }
        }

        return null;
    }

    /// <summary>The issuer when the responder ID names it, otherwise the first certificate in the response the ID names.</summary>
    private static OcspCertificateFields? FindResponder(OcspBasicResponse basic, OcspCertificateFields issuer)
    {
        if (IsResponder(basic, issuer))
        {
            return issuer;
        }

        foreach (byte[] certificate in basic.Certificates)
        {
            OcspCertificateFields candidate = OcspCertificateFields.Read(certificate);
            if (IsResponder(basic, candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>Finds the responder, checks its signature over the response, then its authority to sign for the issuer.</summary>
    private static OcspStapleStatus? CheckResponder(
        OcspBasicResponse basic,
        OcspCertificateFields issuer,
        DateTimeOffset now,
        bool forSchannel,
        Func<byte[], IReadOnlyList<byte[]>, bool>? chainsResponderToTrustAnchor)
    {
        OcspCertificateFields? responder = FindResponder(basic, issuer);
        if (responder is null)
        {
            return OcspStapleStatus.ResponderNotAuthorised;
        }

        if (!Verifies(responder.PublicKey, basic.SignatureAlgorithm, basic.ResponseData, basic.Signature, forSchannel, takesMd5WithRsa: forSchannel))
        {
            return OcspStapleStatus.SignatureInvalid;
        }

        return IsAuthorised(responder, issuer, now, forSchannel)
            || IsTrustedOutsideTheIssuer(responder, issuer, basic, now, chainsResponderToTrustAnchor)
            ? null
            : OcspStapleStatus.ResponderNotAuthorised;
    }

    private static bool IsResponder(OcspBasicResponse basic, OcspCertificateFields candidate) => basic.ResponderName is { } name
        ? name.AsSpan().SequenceEqual(candidate.Subject)
        : basic.ResponderKeyHash.AsSpan().SequenceEqual(SHA1.HashData(candidate.PublicKey.KeyBits));

    /// <summary>RFC 6960 section 4.2.2.2: the issuer itself, or a certificate it issued for OCSP signing that is within its validity and, for Schannel, needs no revocation check.</summary>
    private static bool IsAuthorised(OcspCertificateFields responder, OcspCertificateFields issuer, DateTimeOffset now, bool forSchannel) =>
        ReferenceEquals(responder, issuer)
        || (IsWithinValidity(responder, now, forSchannel)
            && !(forSchannel && NeedsRevocationCheck(responder))
            && IsDelegatedBy(responder, issuer, forSchannel));

    /// <summary>
    /// The Schannel build's other way to trust a responder (ADR-1559, STD-341): one not named as issued by the
    /// certificate's issuer, such as a responder the <c>--cacert</c> root made for an intermediate's leaves, counts
    /// when it names <c>id-kp-OCSPSigning</c>, has not expired and the caller chains it to a trust anchor. CryptoAPI
    /// takes it then whatever its CRL distribution points; a responder the issuer named stays under
    /// <see cref="IsAuthorised" /> and its <c>id-pkix-ocsp-nocheck</c> rule (ADR-1488).
    /// </summary>
    private static bool IsTrustedOutsideTheIssuer(
        OcspCertificateFields responder,
        OcspCertificateFields issuer,
        OcspBasicResponse basic,
        DateTimeOffset now,
        Func<byte[], IReadOnlyList<byte[]>, bool>? chainsResponderToTrustAnchor) =>
        chainsResponderToTrustAnchor is not null
        && responder.CanSignOcspResponses
        && !responder.Issuer.AsSpan().SequenceEqual(issuer.Subject)
        && IsWithinValidity(responder, now, forSchannel: true)
        && chainsResponderToTrustAnchor(responder.Encoded, basic.Certificates);

    /// <summary>Not past <c>notAfter</c>, and not before <c>notBefore</c> except for Schannel; no leeway, as OpenSSL's chain check has none.</summary>
    private static bool IsWithinValidity(OcspCertificateFields responder, DateTimeOffset now, bool forSchannel) =>
        responder.NotAfter >= now && (forSchannel || responder.NotBefore <= now);

    /// <summary>Whether the responder says where its revocation is published (a CRL distribution point or an AIA OCSP location) and does not exempt itself with <c>id-pkix-ocsp-nocheck</c>.</summary>
    private static bool NeedsRevocationCheck(OcspCertificateFields responder) =>
        (responder.HasCrlDistributionPoints || responder.HasAiaOcspLocation) && !responder.HasOcspNoCheck;

    private static bool IsDelegatedBy(OcspCertificateFields responder, OcspCertificateFields issuer, bool forSchannel) =>
        responder.CanSignOcspResponses
        && responder.Issuer.AsSpan().SequenceEqual(issuer.Subject)
        && Verifies(issuer.PublicKey, responder.SignatureAlgorithm, responder.TbsCertificate, responder.Signature, forSchannel, takesMd5WithRsa: false);

    /// <summary>
    /// Whether <paramref name="signature" /> verifies; for Schannel an RSASSA-PSS signature whose MGF1 hash is
    /// not its hash (ADR-1501) and an Ed25519 signature (ADR-1534) never do, as CryptoAPI cannot check either.
    /// An <c>md5WithRSAEncryption</c> signature verifies only when <paramref name="takesMd5WithRsa" /> is set:
    /// for Schannel's check of the response itself, as CryptoAPI takes one there (ADR-1548).
    /// </summary>
    private static bool Verifies(TlsCertificatePublicKey signer, byte[] algorithm, byte[] content, byte[] signature, bool forSchannel, bool takesMd5WithRsa) =>
        OcspSignatureAlgorithm.FindRule(algorithm, signer, takesMd5WithRsa) is { } rule
        && !(forSchannel && IsBeyondCryptoApi(rule))
        && signer.VerifySignature(rule, content, signature) is null;

    /// <summary>Whether CryptoAPI's revocation check cannot verify a signature made by <paramref name="rule" />: Ed25519, or RSASSA-PSS masking under another hash.</summary>
    private static bool IsBeyondCryptoApi(TlsSignatureRule rule) =>
        rule.Kind == TlsSignatureKind.Ed25519
        || (rule.PssEncoding is { } encoding && encoding.MaskHash != rule.Hash);

    /// <summary>Only a SHA-1 <c>CertID</c> names the leaf: curl asks by SHA-1 and takes no answer under another hash (ADR-1431).</summary>
    private static bool NamesCertificate(OcspSingleResponse response, OcspCertificateFields leaf, OcspCertificateFields issuer) =>
        OcspSignatureAlgorithm.FindHash(response.HashAlgorithmOid) == HashAlgorithmName.SHA1
        && response.SerialNumber.AsSpan().SequenceEqual(leaf.SerialNumber)
        && response.IssuerNameHash.AsSpan().SequenceEqual(SHA1.HashData(issuer.Subject))
        && response.IssuerKeyHash.AsSpan().SequenceEqual(SHA1.HashData(issuer.PublicKey.KeyBits));

    /// <summary>Whether the response is current; Schannel (CryptoAPI) does not refuse a <c>thisUpdate</c> in the future or a long time ago, only a <c>nextUpdate</c> in the past.</summary>
    private static bool IsCurrent(OcspSingleResponse response, DateTimeOffset now, bool forSchannel) =>
        (forSchannel || (response.ThisUpdate <= now + Leeway && response.ThisUpdate >= now - MaximumAge))
        && (response.NextUpdate is not { } nextUpdate || (nextUpdate >= now - Leeway && nextUpdate >= response.ThisUpdate));
}
