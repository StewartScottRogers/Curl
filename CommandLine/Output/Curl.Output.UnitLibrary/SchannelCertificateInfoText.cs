using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// The <c>-v</c> lines curl's Schannel build echoes for the server's own certificate, the first of those it extracts, when certificate
/// info is on (<c>-w</c> sets <c>CURLOPT_CERTINFO</c>): <c>Curl_extract_certinfo</c> in
/// <c>lib/vtls/x509asn1.c</c> prints each record as <c>   label: value</c> after the ALPN lines of a
/// handshake and after the host name check of each renegotiation; measured with System32 curl 8.23.0
/// against <c>openssl s_server -www</c> (BL-6912, STD-495, ADR-1998).
/// </summary>
internal static class SchannelCertificateInfoText
{
    /// <summary>Returns the lines for the server's own certificate.</summary>
    /// <param name="handshake">The facts the handshake negotiated.</param>
    /// <returns>The lines, without the <c>* </c> prefix, empty when the server sent no certificate.</returns>
    internal static IReadOnlyList<string> Lines(TlsHandshakeEvent handshake) =>
        handshake.SentCertificates.Count == 0 ? [] : PeerCertificateText.FormatInfoLines(handshake.SentCertificates[0]);
}
