using System.Security.Authentication;

namespace Curl.Networking;

/// <summary>
/// Wraps the failure of an <see cref="System.Net.Security.SslStream" /> handshake whose first server record was malformed
/// and had a TLS content type with a major version above 3, which <see cref="System.Net.Security.SslStream" />'s own
/// exception does not say. The Schannel build reports such a record as <c>SEC_E_INVALID_PARAMETER</c> (STD-370, BL-6594).
/// </summary>
/// <param name="malformedFrameFailure">The handshake failure that named the malformed frame.</param>
/// <param name="isAlertRecord">Whether the record was an alert record, which Schannel reports as <c>SEC_E_ILLEGAL_MESSAGE</c> (STD-407).</param>
internal sealed class ServerRecordVersionAboveTlsException(Exception malformedFrameFailure, bool isAlertRecord = false)
    : AuthenticationException("The server's first record had a TLS content type and a major version above 3.", malformedFrameFailure)
{
    /// <summary>Gets a value indicating whether the record's content type was <c>alert</c> (21).</summary>
    public bool IsAlertRecord { get; } = isAlertRecord;
}
