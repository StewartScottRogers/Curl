using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Reports, as a <c>-v</c> information line, the failure text curl writes with <c>failf</c>
/// before it closes the connection: <c>failf</c> keeps the text for the <c>curl: (NN)</c> line
/// and also writes it under <c>-v</c>, so <c>-v</c> shows it after the ALPN offer and before
/// <c>closing connection #0</c> (curl 8.21.0, measured 2026-10-03, BL-1323, BL-1324).
/// </summary>
/// <remarks>
/// The Schannel build echoes only the failures whose echo has been measured: every exit 60
/// verification failure (<c>SEC_E_UNTRUSTED_ROOT</c>, a revoked or unknown revocation status, the
/// incomplete chain, <c>error 0x...</c>; curl 8.23.0, STD-285, BL-6396), and every exit 35
/// handshake failure, such as <c>schannel: failed to receive handshake, SSL/TLS connection failed</c>
/// for a refused TLS version range, except an IP host that matches none of the certificate's IP names, whose only text is exit 60's
/// generic one (STD-443), and every exit 91 stapled-status refusal, which only <c>--http3</c> can give it (curl 8.24.0 on LibreSSL, ADR-1822); a TLS setup step's failure is echoed through <see cref="ReportSetupFailure" /> (STD-441). The OpenSSL build echoes every exit 35 handshake failure,
/// <c>TLS connect error: ...</c> and a socket error's <c>Recv failure</c> line included
/// (curl 8.23.0, STD-372, BL-6559), every exit 60 refusal, such as
/// <c>SSL certificate problem: unable to get local issuer certificate</c> (curl 8.24.0, STD-471) or the host name
/// mismatch, the exit 98 <c>TLS cert problem</c> of a <c>certificate_required</c> alert (curl 8.24.0, STD-526), every exit 91 stapled-status refusal, such as <c>No OCSP response received</c>, and every setup step's
/// failure (curl 8.23.0, STD-401, STD-451, BL-6710); its exit 90 pin refusal has a line of its own.
/// </remarks>
internal static class TlsFailureEcho
{
    /// <summary>
    /// Reports the failure's text as an information line when the failure is one the build
    /// echoes, and returns the failure, marked as echoed when it was.
    /// </summary>
    /// <param name="events">Where the line goes.</param>
    /// <param name="matchesSchannelBuild">Whether the provider behaves as curl's Schannel build.</param>
    /// <param name="failure">The failed handshake's result.</param>
    /// <returns><paramref name="failure" />, or its copy with <see cref="ConnectResult.IsErrorMessageEchoed" /> set.</returns>
    internal static ConnectResult Report(ITransferEvents events, bool matchesSchannelBuild, ConnectResult failure) =>
        IsEchoed(matchesSchannelBuild, failure) ? Echo(events, failure) : failure;

    /// <summary>
    /// Reports the text of a TLS setup step that failed before the handshake started (a <c>--cert</c> or <c>--key</c>
    /// that does not load, a <c>--ciphers</c> list the build refuses, a <c>--cacert</c> or <c>--crlfile</c> file it cannot
    /// read) as an information line, as both builds' <c>failf</c> write it for every exit code (STD-441, STD-451,
    /// measured with curl 8.23.0).
    /// </summary>
    /// <param name="events">Where the line goes.</param>
    /// <param name="failure">The failed setup's result.</param>
    /// <returns>The copy of <paramref name="failure" /> with <see cref="ConnectResult.IsErrorMessageEchoed" /> set.</returns>
    internal static ConnectResult ReportSetupFailure(ITransferEvents events, ConnectResult failure) => Echo(events, failure);

    private static ConnectResult Echo(ITransferEvents events, ConnectResult failure)
    {
        events.ReportInfo(failure.ErrorMessage!);
        return failure.WithErrorMessageEchoed();
    }

    // An IP host that matches none of the certificate's IP names has no failf text in curl's Schannel
    // build, only exit 60's generic one, so it is not echoed (STD-443, measured with curl 8.23.0).
    private static bool IsEchoed(bool matchesSchannelBuild, ConnectResult failure) =>
        failure.ExitCode is CurlExitCode.SslConnectError or CurlExitCode.SslInvalidCertStatus
        || (matchesSchannelBuild ? IsEchoedBySchannelBuild(failure) : OpenSslEchoedRefusals.Contains(failure.ExitCode));

    private static bool IsEchoedBySchannelBuild(ConnectResult failure) =>
        failure.ExitCode == CurlExitCode.PeerFailedVerification && failure.ErrorMessage != TlsFailureMessages.SchannelIpAddressNotAmongAlternativeNames;

    // What the OpenSSL build echoes beside exits 35 and 91.
    private static readonly CurlExitCode[] OpenSslEchoedRefusals =
        [CurlExitCode.PeerFailedVerification, CurlExitCode.SslClientCert];
}
