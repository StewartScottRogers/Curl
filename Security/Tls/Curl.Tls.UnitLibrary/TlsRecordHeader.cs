namespace Curl.Tls;

/// <summary>Judges whether the first bytes of a record are a TLS record header at all.</summary>
internal static class TlsRecordHeader
{
    /// <summary>
    /// Throws when <paramref name="header" /> is no TLS record header: a content type other than
    /// <c>change_cipher_spec</c>, <c>alert</c>, <c>handshake</c> or <c>application_data</c>, or a major version
    /// other than 3. What Schannel reports as <c>SEC_E_INVALID_TOKEN</c>, as for an HTTP reply, zeros or an SSLv2 record.
    /// </summary>
    /// <param name="header">The record's five header bytes.</param>
    /// <exception cref="TlsAlertException">The header is malformed: <c>unexpected_message</c> for the type, <c>protocol_version</c> for the version.</exception>
    public static void ThrowIfMalformed(ReadOnlySpan<byte> header)
    {
        if (header[0] is < (byte)TlsContentType.ChangeCipherSpec or > (byte)TlsContentType.ApplicationData)
        {
            throw new TlsAlertException(TlsAlertDescription.UnexpectedMessage, false) { IsMalformedRecord = true, IsRecordOfAnotherMajorVersion = header[1] != 3 };
        }

        if (header[1] != 3)
        {
            throw new TlsAlertException(TlsAlertDescription.ProtocolVersion, false) { IsMalformedRecord = true, IsRecordVersionAboveTls = header[1] > 3, MalformedRecordContentType = (TlsContentType)header[0], IsRecordOfAnotherMajorVersion = true };
        }
    }
}
