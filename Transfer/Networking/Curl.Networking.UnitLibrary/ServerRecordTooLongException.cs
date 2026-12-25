using System.Security.Authentication;

namespace Curl.Networking;

/// <summary>
/// Wraps the failure of an <see cref="System.Net.Security.SslStream" /> handshake whose first server record declared a length above the 16384 bytes
/// a record's plaintext may hold, which <see cref="System.Net.Security.SslStream" /> may report as no more than the end of the stream. The OpenSSL
/// build reports it as <c>data length too long</c> (STD-497).
/// </summary>
/// <param name="handshakeFailure">The handshake failure that followed the oversized record's header.</param>
internal sealed class ServerRecordTooLongException(Exception handshakeFailure)
    : AuthenticationException("The server's first record declared a length above the TLS maximum.", handshakeFailure);
