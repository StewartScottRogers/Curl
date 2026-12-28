using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// curl 8.21.0's info-line wording for the structured transfer events, without the
/// <c>* </c> prefix and the line end, shared by <c>-v</c> and the trace dumps (ADR-0046).
/// </summary>
/// <remarks>
/// TLS facts are worded as the caller's <see cref="TlsBackend"/> words them (ADR-0085).
/// </remarks>
internal static class TransferEventInfoText
{
    /// <summary>Returns the <c>Established connection</c> line.</summary>
    /// <param name="opened">The facts about the connection.</param>
    /// <returns>The line.</returns>
    /// <remarks>
    /// Through a Unix domain socket curl 8.21.0 prints <c>Established connection to &lt;path&gt;
    /// (&lt;path&gt; port 0) from  port 0 </c>, the second path cut to 45 characters (measured, BL-507).
    /// A transfer's second connection, such as FTP's passive data connection, is
    /// <c>Established 2nd connection</c> (measured, BL-944).
    /// </remarks>
    public static string ConnectionOpened(ConnectionOpenedEvent opened)
    {
        string established = opened.IsSecondConnection ? "Established 2nd connection" : "Established connection";
        if (opened.UnixSocketRemoteIp is { } unixSocketRemoteIp)
        {
            return $"{established} to {opened.HostName} ({unixSocketRemoteIp} port 0) from  port 0 ";
        }

        return $"{established} to {opened.HostName} ({opened.RemoteEndPoint.Address} port {opened.RemoteEndPoint.Port}) " +
            $"from {opened.LocalEndPoint.Address} port {opened.LocalEndPoint.Port} ";
    }

    /// <summary>Returns the <c>Reusing existing</c> line.</summary>
    /// <param name="reused">The facts about the connection.</param>
    /// <returns>The line.</returns>
    public static string ConnectionReused(ConnectionReusedEvent reused)
    {
        return $"Reusing existing {reused.Scheme}: connection with {(reused.IsProxy ? "proxy" : "host")} {reused.HostName}";
    }

    /// <summary>
    /// Returns the lines a curl build prints for a finished handshake: for Schannel the ALPN
    /// lines, none when no protocol was offered, and only the offer for a
    /// <see cref="TlsHandshakeEvent.Failed"/> one (BL-1149); for OpenSSL those and
    /// <see cref="OpenSslHandshakeText"/>'s. A QUIC handshake under Schannel gets curl.se's
    /// LibreSSL lines, since that is the build that speaks HTTP/3 on Windows (ADR-0144).
    /// </summary>
    /// <param name="handshake">The facts the handshake negotiated.</param>
    /// <param name="tlsBackend">The curl build whose wording to use.</param>
    /// <param name="echoesCertificateInfo">Whether certificate info is on (<c>-w</c>), which makes the Schannel build echo the certificates after the ALPN lines (BL-6912, STD-495).</param>
    /// <returns>The lines, in the order curl prints them.</returns>
    public static IReadOnlyList<string> TlsHandshake(TlsHandshakeEvent handshake, TlsBackend tlsBackend, bool echoesCertificateInfo = false)
    {
        var alpnLines = AlpnLines(handshake);
        if (tlsBackend == TlsBackend.OpenSsl)
        {
            return OpenSslHandshakeText.Lines(handshake, alpnLines);
        }

        return handshake.IsQuic ? OpenSslHandshakeText.LibreSslLines(handshake, alpnLines) : SchannelLines(handshake, alpnLines, echoesCertificateInfo);
    }

    /// <summary>
    /// Returns the <c>SSL Trust</c> lines a curl build prints before a handshake: the OpenSSL
    /// build's (<see cref="OpenSslTrustText"/>), which curl.se's LibreSSL build also prints for
    /// a QUIC connect on Windows (ADR-0144); the Schannel build's <c>schannel:</c> lines
    /// (<see cref="SchannelTrustText"/>) instead.
    /// </summary>
    /// <param name="trust">The trust the connection is set up with.</param>
    /// <param name="tlsBackend">The curl build whose wording to use.</param>
    /// <returns>The lines, in the order curl prints them.</returns>
    public static IReadOnlyList<string> TlsTrust(TlsTrustEvent trust, TlsBackend tlsBackend)
    {
        return tlsBackend == TlsBackend.OpenSsl || trust.IsQuic ? OpenSslTrustText.Lines(trust) : SchannelTrustText.Lines(trust);
    }

    /// <summary>
    /// Returns the info lines a curl build prints for one TLS message: the OpenSSL build's
    /// <c>TLSv1.3 (IN), ...</c> line (<see cref="OpenSslMessageText"/>), when it has one; the
    /// Schannel build's three renegotiation lines for a received session ticket
    /// (<see cref="SchannelRenegotiationText"/>, BL-1089), and none for any other message.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="tlsBackend">The curl build whose wording to use.</param>
    /// <param name="echoesCertificateInfo">Whether certificate info is on, which the Schannel build echoes after a renegotiation's host name check (BL-6912).</param>
    /// <returns>The lines, without the <c>* </c> prefix, in the order curl prints them.</returns>
    public static IReadOnlyList<string> TlsMessage(TlsMessageEvent message, TlsBackend tlsBackend, bool echoesCertificateInfo = false)
    {
        if (tlsBackend == TlsBackend.Schannel)
        {
            return SchannelRenegotiationText.Lines(message, echoesCertificateInfo);
        }

        return OpenSslMessageText.Line(message) is { } line ? [line] : [];
    }

    /// <summary>
    /// Returns curl's <c> public key hash: sha256//...</c> line, leading space and all, when a
    /// <c>sha256//</c> <c>--pinnedpubkey</c> was checked, and none otherwise (ADR-0336, BL-877).
    /// The Schannel build prints it between the two ALPN lines, before the CA file and host name
    /// lines, and again at each renegotiation (BL-6497); the OpenSSL build after the verify result.
    /// </summary>
    /// <param name="handshake">The facts the handshake negotiated.</param>
    /// <returns>The line, or none.</returns>
    internal static IReadOnlyList<string> PinnedPublicKeyHashLines(TlsHandshakeEvent handshake)
    {
        return handshake.PinnedPublicKeyHash is { } hash ? [" public key hash: " + hash] : [];
    }

    private static IReadOnlyList<string> SchannelLines(TlsHandshakeEvent handshake, IReadOnlyList<string> alpnLines, bool echoesCertificateInfo)
    {
        // A failed handshake never reached the server's ALPN answer (BL-1149).
        var hashLines = PinnedPublicKeyHashLines(handshake);
        IEnumerable<string> offerLines = handshake.AlpnOfferReported ? [] : alpnLines.Take(1);
        return [.. offerLines, .. hashLines, .. SchannelVerificationText.Lines(handshake), .. alpnLines.Skip(handshake.Failed ? 2 : 1), .. (echoesCertificateInfo && !handshake.Failed ? SchannelCertificateInfoText.Lines(handshake) : [])];
    }

    private static IReadOnlyList<string> AlpnLines(TlsHandshakeEvent handshake)
    {
        if (handshake.OfferedApplicationProtocols.Count == 0)
        {
            return [];
        }

        return
        [
            "ALPN: curl offers " + string.Join(',', handshake.OfferedApplicationProtocols),
            AlpnAnswerLine(handshake),
        ];
    }

    private static string AlpnAnswerLine(TlsHandshakeEvent handshake)
    {
        if (handshake.NegotiatedApplicationProtocol is not { } accepted)
        {
            return "ALPN: server did not agree on a protocol. Uses default.";
        }

        return handshake.WasDeferredForEarlyData ? $"ALPN: server confirmed to use '{accepted}'" : "ALPN: server accepted " + accepted;
    }
}
