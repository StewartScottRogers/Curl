using System.Security.Authentication;

namespace Curl.Networking;

/// <summary>
/// Wraps the failure of an <see cref="System.Net.Security.SslStream" /> handshake whose first server record was malformed
/// and had a TLS content type with a major version above 3, which <see cref="System.Net.Security.SslStream" />'s own
/// exception does not say. The Schannel build reports such a record as <c>SEC_E_INVALID_PARAMETER</c> (STD-370, BL-6594).
/// </summary>
/// <param name="malformedFrameFailure">The handshake failure that named the malformed frame.</param>
internal sealed class ServerRecordVersionAboveTlsException(Exception malformedFrameFailure)
    : AuthenticationException("The server's first record had a TLS content type and a major version above 3.", malformedFrameFailure);
