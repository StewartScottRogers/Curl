namespace Curl.Tls;

/// <summary>
/// What OpenSSL's record layer (<c>ssl3_read_bytes</c>) makes of the alerts and the empty records a server sends during a
/// handshake: a warning alert is passed over, up to four in a row, as are 32 empty plaintext records in a row, and an alert
/// that is no alert is refused by the client itself (measured with curl 8.24.0 on OpenSSL 3.5.10, STD-497, ADR-1997).
/// One instance serves one handshake, because it counts what it passed over.
/// </summary>
internal sealed class OpenSslHandshakeRecordRules
{
    private const byte WarningLevel = 1;

    private const byte FatalLevel = 2;

    /// <summary>The warning alert in a row at which OpenSSL gives up (its <c>MAX_WARN_ALERT_COUNT</c>).</summary>
    private const int RefusedWarningAlert = 5;

    /// <summary>The most empty records in a row OpenSSL passes over (its <c>MAX_EMPTY_RECORDS</c>).</summary>
    private const int MaximumEmptyRecords = 32;

    private int warningAlerts;

    private int emptyRecords;

    /// <summary>
    /// Takes note of a plaintext record as it arrives, and says whether it is an empty one to pass over. An empty alert or
    /// application data record is not passed over.
    /// </summary>
    /// <param name="type">The record's content type.</param>
    /// <param name="isEmpty">Whether the record has no content.</param>
    /// <returns><see langword="true" /> to read the next record instead.</returns>
    /// <exception cref="TlsAlertException">The record is the 33rd empty one in a row.</exception>
    public bool PassesOver(TlsContentType type, bool isEmpty)
    {
        if (!isEmpty && type != TlsContentType.Alert)
        {
            warningAlerts = 0;
        }

        if (!isEmpty || !MayComeEmpty(type))
        {
            emptyRecords = 0;
            return false;
        }

        CountEmptyRecord();
        return true;
    }

    private static bool MayComeEmpty(TlsContentType type) => type is TlsContentType.Handshake or TlsContentType.ChangeCipherSpec;

    private void CountEmptyRecord()
    {
        emptyRecords++;
        if (emptyRecords > MaximumEmptyRecords)
        {
            throw Refusal(TlsAlertDescription.UnexpectedMessage, TlsReadFault.RecordTooSmall);
        }
    }
    /// <summary>Refuses an alert record that does not hold exactly one alert, which OpenSSL does before it traces the alert.</summary>
    /// <param name="content">The record's content.</param>
    /// <exception cref="TlsAlertException">The content is not two bytes long.</exception>
    public static void CheckHoldsOneAlert(ReadOnlySpan<byte> content)
    {
        if (content.Length != 2)
        {
            throw Refusal(TlsAlertDescription.UnexpectedMessage, TlsReadFault.InvalidAlert);
        }
    }

    /// <summary>
    /// Judges an alert <see cref="CheckHoldsOneAlert" /> let pass: returns for one the handshake goes on after, a warning
    /// below TLS 1.3 or a TLS 1.3 <c>user_canceled</c>, and throws for one that ends it.
    /// </summary>
    /// <param name="content">The alert's level and description.</param>
    /// <param name="isTls13Negotiated">Whether the server has chosen TLS 1.3, whose alerts are fatal whatever their level says.</param>
    /// <exception cref="TlsAlertException">The server ended the handshake, or the client does because of the alert.</exception>
    public void ThrowUnlessPassedOver(ReadOnlySpan<byte> content, bool isTls13Negotiated)
    {
        byte level = content[0];
        TlsAlertDescription alert = (TlsAlertDescription)content[1];
        if (isTls13Negotiated ? alert == TlsAlertDescription.UserCanceled : level == WarningLevel)
        {
            CountWarningAlert();
        }

        if (isTls13Negotiated)
        {
            ThrowUnlessUserCanceled(alert, content);
        }
        else
        {
            ThrowBelowTls13(level, alert, content);
        }
    }

    private void CountWarningAlert()
    {
        warningAlerts++;
        if (warningAlerts == RefusedWarningAlert)
        {
            throw Refusal(TlsAlertDescription.UnexpectedMessage, TlsReadFault.TooManyWarningAlerts);
        }
    }

    private static void ThrowUnlessUserCanceled(TlsAlertDescription alert, ReadOnlySpan<byte> content)
    {
        if (alert != TlsAlertDescription.UserCanceled)
        {
            throw TlsAlertRecord.FromServer(content);
        }
    }

    private static void ThrowBelowTls13(byte level, TlsAlertDescription alert, ReadOnlySpan<byte> content)
    {
        if (level is not (WarningLevel or FatalLevel))
        {
            throw Refusal(TlsAlertDescription.IllegalParameter, TlsReadFault.UnknownAlertType);
        }

        if (level == FatalLevel || alert == TlsAlertDescription.CloseNotify)
        {
            throw TlsAlertRecord.FromServer(content);
        }

        if (alert == TlsAlertDescription.NoRenegotiation)
        {
            throw Refusal(TlsAlertDescription.HandshakeFailure, TlsReadFault.NoRenegotiation);
        }
    }

    private static TlsAlertException Refusal(TlsAlertDescription alert, TlsReadFault fault) => new(alert, false) { ReadFault = fault };
}
