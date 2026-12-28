using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// OpenSSL's refusal of a chain that holds a key or a signature too weak for the security level: 66 for the
/// server's own key, 67 for an issuer's key and 68 for a signature below the trust anchor's (STD-519, BL-6975,
/// ADR-1684).
/// </summary>
internal sealed partial class ServerCertificateVerification
{
    /// <summary>
    /// Gets the OpenSSL security level the chain is held to, from the handshake's own <c>--ciphers</c>
    /// (<see cref="OpenSslSecurityLevel" />); 0, which holds it to nothing, in the Schannel build.
    /// </summary>
    internal int SecurityLevel { get; init; } = matchesSchannelBuild ? 0 : OpenSslSecurityLevel.Of(options);

    // The verify results OpenSSL reaches before it looks at the issuers' keys and the signatures: it first builds the
    // chain (2, 18, 19, 20, 28) and checks its extensions and purpose (25, 26, 79). Dates, names, revocation lists
    // and signatures come later, so a chain that is weak and also fails one of those is refused for the weakness
    // (measured with curl 8.24.0 on OpenSSL 3.5.10 and 4.1.1).
    private static readonly long?[] VerifyResultsBeforeSecurityLevel =
    [
        OpenSslVerifyResult.UnableToGetIssuerCertificate,
        OpenSslVerifyResult.DepthZeroSelfSignedCertificate,
        OpenSslVerifyResult.SelfSignedCertificateInChain,
        OpenSslVerifyResult.UnableToGetIssuerCertificateLocally,
        OpenSslVerifyResult.PathLengthExceeded,
        UnsuitablePurposeVerifyResult,
        CertificateRejectedVerifyResult,
        OpenSslVerifyResult.InvalidCaCertificate,
    ];

    // The verdict every other check reached, unless OpenSSL would have stopped at a weak certificate first. Under -k
    // only what %{ssl_verify_result} reports changes, and only for the server's own key: curl then loads no trust
    // anchor, so OpenSSL stops at the missing issuer before it judges any other certificate (measured).
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) WithSecurityLevelRefusal(
        (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) judged,
        X509Chain? chain,
        X509Certificate2Collection anchorsBesideSystemStore,
        ReadOnlyMemory<byte>[] peerCertificates)
    {
        if (SecurityLevelVerifyResult(chain, anchorsBesideSystemStore, judged.Observed.VerifyResult) is not { } verifyResult)
        {
            return WithSuiteBRefusal(judged, chain, anchorsBesideSystemStore, peerCertificates);
        }

        return options.Insecure
            ? (judged.Observed with { Verified = false, VerifyResult = verifyResult }, judged.Failure)
            : (new PeerVerification(false, verifyResult, peerCertificates),
                (CurlExitCode.PeerFailedVerification, OpenSslHandshakeVerifyFailurePrefix + TlsFailureMessages.OpenSslSecurityLevelError(verifyResult)));
    }

    private long? SecurityLevelVerifyResult(X509Chain? chain, X509Certificate2Collection anchorsBesideSystemStore, long? otherVerifyResult)
    {
        X509Certificate2[] certificates = chain is null ? [] : OpenSslVerifyResult.CertificatesOf(chain);
        if (SecurityLevel == 0 || certificates.Length == 0)
        {
            return null;
        }

        if (CertificateSecurityLevel.OfKey(certificates[0]) < SecurityLevel)
        {
            return OpenSslVerifyResult.ServerKeyTooWeak;
        }

        return VerificationStopsBeforeSecurityLevel(otherVerifyResult)
            ? null
            : OnVerifiedCertificates(chain!, anchorsBesideSystemStore, WeakIssuerOrSignature);
    }

    private bool VerificationStopsBeforeSecurityLevel(long? otherVerifyResult) =>
        options.Insecure || VerifyResultsBeforeSecurityLevel.Contains(otherVerifyResult);

    // With --capath roots beside the system store, the chain rebuilt against them is the one OpenSSL verifies when
    // it reaches one of them.
    private long? OnVerifiedCertificates(X509Chain chain, X509Certificate2Collection anchorsBesideSystemStore, Func<X509Certificate2[], long?> judge)
    {
        using var rebuilt = RebuildAgainstAnchors(chain, anchorsBesideSystemStore, requireServerAuthentication: true, out _);
        return judge(CertificatesThroughTrustAnchor(rebuilt is not null && ListsAnAnchorCandidate(rebuilt) ? rebuilt : chain));
    }

    // OpenSSL's check_auth_level: up the chain, each issuer's key and then the signature over the certificate.
    // The last certificate is the trust anchor, whose own signature proves nothing and is not judged.
    private long? WeakIssuerOrSignature(X509Certificate2[] certificates)
    {
        for (var depth = 0; depth < certificates.Length; depth++)
        {
            if (depth > 0 && CertificateSecurityLevel.OfKey(certificates[depth]) < SecurityLevel)
            {
                return OpenSslVerifyResult.IssuerKeyTooWeak;
            }

            if (depth < certificates.Length - 1 && CertificateSecurityLevel.OfSignature(certificates[depth]) < SecurityLevel)
            {
                return OpenSslVerifyResult.SignatureDigestTooWeak;
            }
        }

        return null;
    }

    // curl sets X509_V_FLAG_PARTIAL_CHAIN, so OpenSSL's chain ends at the lowest certificate above the server's own
    // that the trust store lists, self-signed or not; without one it is the whole chain built.
    private static X509Certificate2[] CertificatesThroughTrustAnchor(X509Chain chain)
    {
        var certificates = OpenSslVerifyResult.CertificatesOf(chain);
        for (var depth = 1; depth < certificates.Length; depth++)
        {
            if (ListsCertificate(chain.ChainPolicy.CustomTrustStore, certificates[depth]))
            {
                return certificates[..(depth + 1)];
            }
        }

        return certificates;
    }
}
