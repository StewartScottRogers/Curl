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
/// for a refused TLS version range. The OpenSSL build echoes every exit 35 handshake failure,
/// <c>TLS connect error: ...</c> and a socket error's <c>Recv failure</c> line included
/// (curl 8.23.0, STD-372, BL-6559); its exit 60 lines are not reported here.
/// </remarks>
internal static class TlsFailureEcho
{
    /// <summary>
    /// Reports the failure's text as an information line when the failure is one the build
    /// echoes, and returns the failure unchanged.
    /// </summary>
    /// <param name="events">Where the line goes.</param>
    /// <param name="matchesSchannelBuild">Whether the provider behaves as curl's Schannel build.</param>
    /// <param name="failure">The failed handshake's result.</param>
    /// <returns><paramref name="failure" />.</returns>
    internal static ConnectResult Report(ITransferEvents events, bool matchesSchannelBuild, ConnectResult failure)
    {
        if (IsEchoed(matchesSchannelBuild, failure))
        {
            events.ReportInfo(failure.ErrorMessage!);
        }

        return failure;
    }

    // An IP host that matches none of the certificate's IP names has no failf text in curl's Schannel
    // build, only exit 60's generic one, so it is not echoed (STD-443, measured with curl 8.23.0).
    private static bool IsEchoed(bool matchesSchannelBuild, ConnectResult failure) =>
        failure.ExitCode == CurlExitCode.SslConnectError
        || (matchesSchannelBuild
            && failure.ExitCode == CurlExitCode.PeerFailedVerification
            && failure.ErrorMessage != TlsFailureMessages.SchannelIpAddressNotAmongAlternativeNames);
}
