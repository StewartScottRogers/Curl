using System.Security.Authentication;

namespace Curl.Networking;

/// <summary>
/// Wraps the failure of an <see cref="System.Net.Security.SslStream" /> handshake whose first server byte was <c>0x80</c>, an SSLv2-format record header,
/// which <see cref="System.Net.Security.SslStream" /> waits on and reports as an unexpected end of the stream. The Schannel build reports it
/// as <c>SEC_E_INVALID_TOKEN</c> (STD-407).
/// </summary>
/// <param name="handshakeFailure">The handshake failure that followed the SSLv2-format header.</param>
internal sealed class ServerSslv2RecordException(Exception handshakeFailure)
    : AuthenticationException("The server's first record had an SSLv2-format header.", handshakeFailure);
