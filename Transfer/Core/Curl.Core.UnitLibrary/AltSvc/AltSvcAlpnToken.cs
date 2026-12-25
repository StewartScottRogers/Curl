namespace Curl.Core.AltSvc;

/// <summary>Converts <see cref="AltSvcAlpn" /> to and from its ALPN token.</summary>
public static class AltSvcAlpnToken
{
    /// <summary>
    /// Reads an ALPN token as libcurl's <c>Curl_alpn2alpnid</c> does: exactly <c>h1</c>,
    /// <c>h2</c> or <c>h3</c>, or <c>http/1.1</c> for <c>h1</c>; <c>H2</c>, <c>HTTP/1.1</c>
    /// or any other token is unknown.
    /// </summary>
    /// <param name="token">The token.</param>
    /// <returns>The version, or <see langword="null" /> when the token is unknown.</returns>
    public static AltSvcAlpn? Parse(ReadOnlySpan<char> token) => token switch
    {
        "h1" or "http/1.1" => AltSvcAlpn.H1,
        "h2" => AltSvcAlpn.H2,
        "h3" => AltSvcAlpn.H3,
        _ => null,
    };

    /// <summary>
    /// Reads a protocol-id of an <c>Alt-Svc</c> header as curl 8.24.0 does ("altsvc:
    /// percent-decode the protocol-id before mapping", RFC 7838 section 3): a protocol-id with
    /// a <c>%</c> is percent-decoded first, a <c>%</c> not followed by two hex digits staying as
    /// it is; one that decodes to a control character is unknown.
    /// </summary>
    /// <param name="protocolId">The protocol-id as received.</param>
    /// <returns>The version, or <see langword="null" /> when the protocol-id is unknown.</returns>
    public static AltSvcAlpn? ParseProtocolId(ReadOnlySpan<char> protocolId)
    {
        if (!protocolId.Contains('%'))
        {
            return Parse(protocolId);
        }

        System.Text.StringBuilder decoded = new(protocolId.Length);
        int index = 0;
        while (index < protocolId.Length)
        {
            bool escaped = TryReadEscape(protocolId, index, out char character);
            decoded.Append(escaped ? character : protocolId[index]);
            index += escaped ? 3 : 1;
        }

        return Parse(decoded.ToString());
    }

    /// <summary>Reads <c>%</c> and two hex digits at <paramref name="index" />, as curl's <c>Curl_urldecode</c> does: nothing less than three characters left is an escape.</summary>
    private static bool TryReadEscape(ReadOnlySpan<char> text, int index, out char character)
    {
        byte value = 0;
        bool escaped = index + 2 < text.Length
            && text[index] == '%'
            && byte.TryParse(text.Slice(index + 1, 2), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out value);
        character = (char)value;        return escaped;
    }
    /// <summary>Gives the token curl writes for <paramref name="alpn" />.</summary>
    /// <param name="alpn">The version.</param>
    /// <returns><c>h1</c>, <c>h2</c> or <c>h3</c>.</returns>
    public static string Format(AltSvcAlpn alpn) => alpn switch
    {
        AltSvcAlpn.H1 => "h1",
        AltSvcAlpn.H2 => "h2",
        _ => "h3",
    };
}
