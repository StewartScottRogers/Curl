using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// What <c>--cert-status</c> finds in the OCSP response a server stapled to a certificate that was otherwise accepted, as
/// curl 8.24.0's <c>verifystatus()</c> finds it once the handshake is over, over TCP and QUIC alike (ADR-1795).
/// </summary>
internal static class StapledCertificateStatus
{
    /// <summary>
    /// Checks the staple. The certificate's issuer is looked for in the chain that verified, so a server need not send it; without
    /// one, in what the server sent.
    /// </summary>
    /// <param name="verifier">The verifier the handshake handed the certificate and its staple to.</param>
    /// <param name="insecure">
    /// Whether <c>-k</c> is given. No responder is then trusted, so a response that would have been read is
    /// <see cref="OcspStapleStatus.SignatureInvalid" /> (ADR-0862).
    /// </param>
    /// <param name="now">The time the response is judged at.</param>
    /// <returns>The outcome; only <see cref="OcspStapleOutcome.IsGood" /> lets the transfer go on.</returns>
    internal static OcspStapleOutcome Check(HandBuiltCertificateVerifier verifier, bool insecure, DateTimeOffset now)
    {
        var chain = verifier.Observed.Verified ? verifier.Observed.Chain : verifier.PeerCertificates;
        var outcome = OcspStapleVerifier.Verify(verifier.Presented!.OcspResponse, [.. chain.Select(der => der.ToArray())], now);
        return insecure && !IsRefusedBeforeItsResponderIsJudged(outcome.Status)
            ? new OcspStapleOutcome(OcspStapleStatus.SignatureInvalid)
            : outcome;
    }

    /// <summary>
    /// Reports a handshake's <c>-v</c> lines with the status line where curl prints it: after the verify result and before the
    /// <c> public key hash:</c> line, which is left out when the status is refused, because the pin is then never judged.
    /// </summary>
    /// <param name="events">Receives the handshake and the lines.</param>
    /// <param name="handshake">The handshake.</param>
    /// <param name="status">What <see cref="Check" /> found, or <see langword="null" /> when the status was not checked.</param>
    internal static void ReportHandshake(ITransferEvents events, TlsHandshakeEvent handshake, OcspStapleOutcome? status)
    {
        events.ReportTlsHandshake(status is null ? handshake : handshake with { PinnedPublicKeyHash = null });
        CertificateStatusText.Report(events, status);
        if (status is { IsGood: true } && handshake.PinnedPublicKeyHash is { } hash)
        {
            events.ReportInfo(" public key hash: " + hash);
        }
    }

    private static bool IsRefusedBeforeItsResponderIsJudged(OcspStapleStatus status) =>
        status is OcspStapleStatus.NoResponse or OcspStapleStatus.Malformed or OcspStapleStatus.Unsuccessful;
}
