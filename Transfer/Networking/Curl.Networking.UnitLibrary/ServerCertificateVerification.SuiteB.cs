using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// OpenSSL's refusal of a chain that Suite B does not allow (<see cref="OpenSslSuiteBChain" />, BL-7513).
/// </summary>
internal sealed partial class ServerCertificateVerification
{
    // OpenSSL checks Suite B after the chain is built and its extensions, security level, host name and revocation
    // are checked, and before the signatures, dates and name constraints: only these verdicts give way to it.
    private static readonly long?[] VerifyResultsAfterSuiteB = [null, 0, 7, 9, 10, 47, 48, 49, 51, 53];

    // Under -k curl loads no trust anchor, so OpenSSL stops at the missing issuer first (measured).
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) WithSuiteBRefusal(
        (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) judged,
        X509Chain? chain,
        X509Certificate2Collection anchorsBesideSystemStore,
        ReadOnlyMemory<byte>[] peerCertificates)
    {
        if (SuiteBVerifyResult(chain, anchorsBesideSystemStore, judged.Observed.VerifyResult) is not { } verifyResult)
        {
            return judged;
        }

        return (new PeerVerification(false, verifyResult, peerCertificates),
            (CurlExitCode.PeerFailedVerification, OpenSslHandshakeVerifyFailurePrefix + OpenSslSuiteBChain.ErrorText(verifyResult)));
    }

    private long? SuiteBVerifyResult(X509Chain? chain, X509Certificate2Collection anchorsBesideSystemStore, long? otherVerifyResult)
    {
        var suiteB = matchesSchannelBuild || options.Insecure ? null : OpenSslSuiteB.Of(options);
        return suiteB is null || chain is null || !VerifyResultsAfterSuiteB.Contains(otherVerifyResult)
            ? null
            : OnVerifiedCertificates(chain, anchorsBesideSystemStore, certificates => new OpenSslSuiteBChain(suiteB).Refusal(certificates));
    }
}
