using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// The <c>-v</c> lines curl's Schannel build echoes for the certificates it extracts when certificate
/// info is on (<c>-w</c> sets <c>CURLOPT_CERTINFO</c>): <c>Curl_extract_certinfo</c> in
/// <c>lib/vtls/x509asn1.c</c> prints each record as <c>   label: value</c> after the ALPN lines of a
/// handshake and after the host name check of each renegotiation; measured with System32 curl 8.23.0
/// against <c>openssl s_server -www</c> (BL-6912, STD-495).
/// </summary>
internal static class SchannelCertificateInfoText
{
    /// <summary>Returns the lines for the certificates the server sent.</summary>
    /// <param name="handshake">The facts the handshake negotiated.</param>
    /// <returns>The lines, without the <c>* </c> prefix, certificate by certificate.</returns>
    internal static IReadOnlyList<string> Lines(TlsHandshakeEvent handshake)
    {
        var lines = new List<string>();
        foreach (var certificate in handshake.SentCertificates)
        {
            lines.AddRange(PeerCertificateText.FormatInfoLines(certificate));
        }

        return lines;
    }
}
